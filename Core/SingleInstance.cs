using System;
using System.IO;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;

partial class Savepunkt
{
    // One running copy per settings folder. Installed and portable copies use
    // different folders and can still run side by side.
    sealed class SingleInstance : IDisposable
    {
        readonly Mutex gate;
        readonly EventWaitHandle request, work;
        readonly ManualResetEvent stop = new ManualResetEvent(false);
        Thread listener;
        bool owned;

        public SingleInstance(string folder)
        {
            string id;
            using (var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(Path.GetFullPath(folder).TrimEnd('\\').ToUpperInvariant())))
                id = Hash(stream).Replace('/', '_').Replace('+', '-').TrimEnd('=');
            // An elevated copy must stay reachable from a normal one.
            var user = WindowsIdentity.GetCurrent().User;
            var mutexAccess = new MutexSecurity();
            mutexAccess.AddAccessRule(new MutexAccessRule(user, MutexRights.FullControl, AccessControlType.Allow));
            var eventAccess = new EventWaitHandleSecurity();
            eventAccess.AddAccessRule(new EventWaitHandleAccessRule(user, EventWaitHandleRights.FullControl, AccessControlType.Allow));
            bool created;
            gate = new Mutex(false, @"Local\Savepunkt-" + id, out created, mutexAccess);
            request = new EventWaitHandle(false, EventResetMode.ManualReset, @"Local\Savepunkt-show-" + id, out created, eventAccess);
            work = new EventWaitHandle(false, EventResetMode.ManualReset, @"Local\Savepunkt-run-" + id, out created, eventAccess);
        }

        public bool Acquire(int milliseconds)
        {
            if (owned) return true;
            try { owned = gate.WaitOne(milliseconds); }
            catch (AbandonedMutexException) { owned = true; }
            return owned;
        }

        // Ask the running copy to show itself, or to run its schedule. A copy
        // that is closing never answers, so this one takes over when the gate
        // opens. Returns true when this copy should start.
        public bool AcquireOrAsk(int milliseconds, bool schedule, out bool answered)
        {
            answered = false; var signal = schedule ? work : request;
            if (Acquire(0)) { signal.Reset(); return true; }
            if (!schedule) AllowSetForegroundWindow(-1);
            signal.Set();
            var until = DateTime.UtcNow.AddMilliseconds(milliseconds);
            while (DateTime.UtcNow < until)
            {
                if (Acquire(100)) { signal.Reset(); return true; }
                if (!signal.WaitOne(0)) { answered = true; return false; }
            }
            return false;
        }

        public void Listen(Action show, Action run)
        {
            if (listener != null) return;
            stop.Reset();
            listener = new Thread(() =>
            {
                int signal;
                while ((signal = WaitHandle.WaitAny(new WaitHandle[] { stop, request, work })) != 0)
                {
                    if (signal == 1) { request.Reset(); show(); } else { work.Reset(); run(); }
                }
            }) { IsBackground = true };
            listener.Start();
        }

        public void StopListening()
        {
            if (listener == null) return;
            stop.Set(); listener.Join(); listener = null;
        }

        // Call from the thread that acquired the gate.
        public void Dispose()
        {
            StopListening();
            if (owned) { gate.ReleaseMutex(); owned = false; }
            gate.Dispose(); request.Dispose(); work.Dispose(); stop.Dispose();
        }
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool AllowSetForegroundWindow(int process);

    static SingleInstance instance;
    static bool StartInstance(string[] args)
    {
        try { instance = new SingleInstance(store); }
        catch (Exception ex)
        {
            if (!(ex is UnauthorizedAccessException) && !(ex is IOException) && !(ex is WaitHandleCannotBeOpenedException)) throw;
            System.Windows.MessageBox.Show("Could not check for another running copy. " + ex.Message, "Savepunkt");
            return false;
        }
        bool answered = false, quiet = args.Length > 0 && (args[0] == "--scheduled" || args[0] == RunArgument);
        bool start = args.Length > 0 && args[0] == "--scheduled" ? instance.Acquire(0) : instance.AcquireOrAsk(30000, quiet, out answered);
        if (start) return true;
        if (!answered && !quiet)
            System.Windows.MessageBox.Show("Savepunkt is already running but does not respond. Close it and try again.", "Savepunkt");
        instance.Dispose(); instance = null;
        return false;
    }
    static void ListenForLaunch()
    {
        if (instance != null) instance.Listen(() => w.Dispatcher.BeginInvoke(new Action(Reveal)), () => w.Dispatcher.BeginInvoke(new Action(() => { if (prefs.ByProfile) { scheduleRequested = true; Scheduled(); } })));
    }
    static void Reveal()
    {
        if (exiting || w.Dispatcher.HasShutdownStarted) return;
        if (!w.IsVisible || w.WindowState == System.Windows.WindowState.Minimized) ShowMain();
        else w.Activate();
    }
}
