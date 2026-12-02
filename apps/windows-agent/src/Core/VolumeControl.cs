using System;
using System.Runtime.InteropServices;

namespace GASW.Core
{
    /// <summary>
    /// Windows master volume through the Core Audio endpoint (the same slider
    /// as the taskbar). Uses COM directly so the agent stays dependency-free.
    /// </summary>
    public static class VolumeControl
    {
        [ComImport]
        [Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
        class MMDeviceEnumeratorComObject
        {
        }

        enum EDataFlow { eRender = 0, eCapture = 1, eAll = 2 }
        enum ERole { eConsole = 0, eMultimedia = 1, eCommunications = 2 }

        [ComImport]
        [Guid("A95664D2-9614-4F35-A746-DE8DB63617E6")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDeviceEnumerator
        {
            int EnumAudioEndpoints(EDataFlow dataFlow, int stateMask, out IntPtr devices);
            int GetDefaultAudioEndpoint(EDataFlow dataFlow, ERole role, out IMMDevice endpoint);
        }

        [ComImport]
        [Guid("D666063F-1587-4E43-81F1-B948E807363F")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDevice
        {
            int Activate(ref Guid iid, int clsCtx, IntPtr activationParams,
                [MarshalAs(UnmanagedType.IUnknown)] out object interfacePointer);
        }

        [ComImport]
        [Guid("5CDF2C82-841E-4546-9722-0CF74078229A")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioEndpointVolume
        {
            int RegisterControlChangeNotify(IntPtr notify);
            int UnregisterControlChangeNotify(IntPtr notify);
            int GetChannelCount(out uint channelCount);
            int SetMasterVolumeLevel(float levelDb, Guid eventContext);
            int SetMasterVolumeLevelScalar(float level, Guid eventContext);
            int GetMasterVolumeLevel(out float levelDb);
            int GetMasterVolumeLevelScalar(out float level);
            int SetChannelVolumeLevel(uint channel, float levelDb, Guid eventContext);
            int SetChannelVolumeLevelScalar(uint channel, float level, Guid eventContext);
            int GetChannelVolumeLevel(uint channel, out float levelDb);
            int GetChannelVolumeLevelScalar(uint channel, out float level);
            int SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, Guid eventContext);
            int GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
        }

        static readonly Guid IidAudioEndpointVolume =
            typeof(IAudioEndpointVolume).GUID;

        static IAudioEndpointVolume OpenEndpoint()
        {
            var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
            IMMDevice device;
            int hr = enumerator.GetDefaultAudioEndpoint(EDataFlow.eRender, ERole.eMultimedia, out device);
            if (hr != 0 || device == null) throw new InvalidOperationException("没有可用的默认音频输出设备");
            try
            {
                Guid iid = IidAudioEndpointVolume;
                object obj;
                hr = device.Activate(ref iid, 23 /* CLSCTX_ALL */, IntPtr.Zero, out obj);
                if (hr != 0 || obj == null) throw new InvalidOperationException("无法打开主音量控制");
                return (IAudioEndpointVolume)obj;
            }
            finally
            {
                try { Marshal.ReleaseComObject(device); } catch { }
                try { Marshal.ReleaseComObject(enumerator); } catch { }
            }
        }

        public static int GetPercent()
        {
            var endpoint = OpenEndpoint();
            try
            {
                float scalar;
                int hr = endpoint.GetMasterVolumeLevelScalar(out scalar);
                if (hr != 0) throw new InvalidOperationException("读取主音量失败");
                return (int)Math.Round(Math.Max(0, Math.Min(1, scalar)) * 100);
            }
            finally { try { Marshal.ReleaseComObject(endpoint); } catch { } }
        }

        public static void SetPercent(int percent)
        {
            if (percent < 0 || percent > 100) throw new ArgumentOutOfRangeException("percent", "主音量必须在 0–100 之间");
            var endpoint = OpenEndpoint();
            try
            {
                float scalar = percent / 100f;
                int hr = endpoint.SetMasterVolumeLevelScalar(scalar, Guid.Empty);
                if (hr != 0) throw new InvalidOperationException("设置主音量失败");
            }
            finally { try { Marshal.ReleaseComObject(endpoint); } catch { } }
        }
    }
}
