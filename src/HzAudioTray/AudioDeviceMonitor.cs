using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using HzAudioTray.Native;

namespace HzAudioTray;

/// <summary>
/// 既定の再生デバイス名の取得と切り替えを行い、デバイスの変化を通知する。
/// Changed はオーディオサービスのスレッドから呼ばれるので、受け手側で UI スレッドへ戻すこと。
/// </summary>
internal sealed class AudioDeviceMonitor : IDisposable
{
    private readonly IMMDeviceEnumerator _enumerator;
    private readonly NotificationClient _client;
    private readonly bool _registered;
    private bool _disposed;

    public AudioDeviceMonitor()
    {
        _enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
        _client = new NotificationClient(this);
        _registered = _enumerator.RegisterEndpointNotificationCallback(_client) == CoreAudioNative.S_OK;
    }

    public event EventHandler? Changed;

    /// <summary>既定の再生デバイスの表示名。デバイスがないときは null。</summary>
    public string? GetDefaultOutputName()
    {
        if (_disposed)
        {
            return null;
        }

        var hr = _enumerator.GetDefaultAudioEndpoint(EDataFlow.Render, ERole.Console, out var device);
        if (hr != CoreAudioNative.S_OK || device is null)
        {
            return null;
        }

        try
        {
            return ReadFriendlyName(device);
        }
        finally
        {
            Marshal.ReleaseComObject(device);
        }
    }

    /// <summary>有効な再生デバイスの一覧 (Windows の列挙順)。</summary>
    public IReadOnlyList<AudioOutputDevice> GetOutputDevices()
    {
        var devices = new List<AudioOutputDevice>();
        if (_disposed)
        {
            return devices;
        }

        var defaultId = GetDefaultOutputId();
        var hr = _enumerator.EnumAudioEndpoints(EDataFlow.Render, CoreAudioNative.DEVICE_STATE_ACTIVE, out var collection);
        if (hr != CoreAudioNative.S_OK || collection is null)
        {
            return devices;
        }

        try
        {
            if (collection.GetCount(out var count) != CoreAudioNative.S_OK)
            {
                return devices;
            }

            for (uint i = 0; i < count; i++)
            {
                if (collection.Item(i, out var device) != CoreAudioNative.S_OK || device is null)
                {
                    continue;
                }

                try
                {
                    if (device.GetId(out var id) != CoreAudioNative.S_OK || string.IsNullOrEmpty(id))
                    {
                        continue;
                    }

                    var name = ReadFriendlyName(device);
                    var isDefault = string.Equals(id, defaultId, StringComparison.OrdinalIgnoreCase);
                    devices.Add(new AudioOutputDevice(id!, string.IsNullOrWhiteSpace(name) ? id! : name!, isDefault));
                }
                finally
                {
                    Marshal.ReleaseComObject(device);
                }
            }
        }
        finally
        {
            Marshal.ReleaseComObject(collection);
        }

        return devices;
    }

    /// <summary>
    /// 既定の再生デバイスを切り替える。Windows の設定画面と同じく、コンソールとマルチメディアの役割を切り替え、
    /// 通信用の既定デバイスはそのままにする。
    /// </summary>
    /// <exception cref="COMException">切り替えに失敗したとき。</exception>
    /// <exception cref="InvalidCastException">IPolicyConfig が使えない Windows のとき。</exception>
    public void SetDefaultOutput(string deviceId)
    {
        var policy = (IPolicyConfig)new PolicyConfigClientComObject();
        try
        {
            foreach (var role in new[] { ERole.Console, ERole.Multimedia })
            {
                var hr = policy.SetDefaultEndpoint(deviceId, role);
                if (hr != CoreAudioNative.S_OK)
                {
                    Marshal.ThrowExceptionForHR(hr);
                }
            }
        }
        finally
        {
            Marshal.ReleaseComObject(policy);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_registered)
        {
            _enumerator.UnregisterEndpointNotificationCallback(_client);
        }

        Marshal.ReleaseComObject(_enumerator);
    }

    private string? GetDefaultOutputId()
    {
        var hr = _enumerator.GetDefaultAudioEndpoint(EDataFlow.Render, ERole.Console, out var device);
        if (hr != CoreAudioNative.S_OK || device is null)
        {
            return null;
        }

        try
        {
            return device.GetId(out var id) == CoreAudioNative.S_OK ? id : null;
        }
        finally
        {
            Marshal.ReleaseComObject(device);
        }
    }

    private static string? ReadFriendlyName(IMMDevice device)
    {
        if (device.OpenPropertyStore(CoreAudioNative.STGM_READ, out var store) != CoreAudioNative.S_OK || store is null)
        {
            return null;
        }

        try
        {
            var key = CoreAudioNative.DeviceFriendlyName;
            if (store.GetValue(ref key, out var value) != CoreAudioNative.S_OK)
            {
                return null;
            }

            try
            {
                return value.VarType == CoreAudioNative.VT_LPWSTR ? Marshal.PtrToStringUni(value.Pointer) : null;
            }
            finally
            {
                CoreAudioNative.PropVariantClear(ref value);
            }
        }
        finally
        {
            Marshal.ReleaseComObject(store);
        }
    }

    private void RaiseChanged() => Changed?.Invoke(this, EventArgs.Empty);

    /// <summary>
    /// コールバック内では待機や Core Audio の再呼び出しをしてはいけないので、通知を中継するだけにする。
    /// </summary>
    private sealed class NotificationClient : IMMNotificationClient
    {
        private readonly AudioDeviceMonitor _owner;

        public NotificationClient(AudioDeviceMonitor owner) => _owner = owner;

        public int OnDeviceStateChanged(string deviceId, uint newState) => Notify();

        public int OnDeviceAdded(string deviceId) => Notify();

        public int OnDeviceRemoved(string deviceId) => Notify();

        public int OnDefaultDeviceChanged(EDataFlow flow, ERole role, string? defaultDeviceId) =>
            flow == EDataFlow.Render ? Notify() : CoreAudioNative.S_OK;

        // 音量以外にも頻繁に飛んでくるうえ、表示名の変更は定期更新で拾えるので無視する。
        public int OnPropertyValueChanged(string deviceId, PropertyKey key) => CoreAudioNative.S_OK;

        private int Notify()
        {
            _owner.RaiseChanged();
            return CoreAudioNative.S_OK;
        }
    }
}
