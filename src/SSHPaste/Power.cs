using System.Runtime.InteropServices;

namespace SSHPaste;

// SystemEvents.PowerModeChanged는 화면만 끄고 쉬는 노트북(모던 대기)이나 사람이 깨우지 않은 경우를 놓칠 수 있다.
internal sealed class Power : IDisposable
{
    delegate int Callback(IntPtr context,int type,IntPtr setting);
    [StructLayout(LayoutKind.Sequential)]
    struct Subscription { public Callback Callback; public IntPtr Context; }
    [DllImport("powrprof.dll")]
    static extern int PowerRegisterSuspendResumeNotification(int flags,ref Subscription recipient,out IntPtr handle);
    [DllImport("powrprof.dll")]
    static extern int PowerUnregisterSuspendResumeNotification(IntPtr handle);

    const int UseCallback = 2, ResumeAutomatic = 0x12; // 깨어날 때마다 한 번 온다.
    Subscription subscription;
    readonly IntPtr handle;
    public bool Registered { get; }

    public Power(Action resumed)
    {
        subscription = new() { Callback = (_,type,_) => { if (type == ResumeAutomatic) resumed(); return 0; } };
        Registered = PowerRegisterSuspendResumeNotification(UseCallback,ref subscription,out handle) == 0;
    }

    public void Dispose() { if (Registered) PowerUnregisterSuspendResumeNotification(handle); }
}
