using System;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using UnityEditor;

namespace CodeMode.Editor.Utilities
{
    /// <summary>
    /// Async utilities for Unity Editor that preserve main-thread execution,
    /// replacing UniTask.Yield() / UniTask.DelayFrame() with EditorApplication.delayCall-based awaiters.
    /// </summary>
    public static class EditorAsync
    {
        /// <summary>
        /// Yields execution until the next editor frame, resuming on the main thread.
        /// Equivalent to UniTask.Yield() / UniTask.DelayFrame(1) in the editor context.
        /// <para>
        /// Memory-safe: EditorApplication.delayCall is a fire-once delegate — Unity automatically
        /// clears all registered callbacks after invoking them, so no manual unsubscription is needed.
        /// </para>
        /// </summary>
        public static Task Yield()
        {
            var tcs = new TaskCompletionSource<bool>();
            // delayCall fires once then Unity clears it — no explicit -= required
            EditorApplication.delayCall += () => tcs.TrySetResult(true);
            WakeMainLoop();
            return tcs.Task;
        }

        /// <summary>
        /// Wakes the editor main loop so EditorApplication.update / delayCall run promptly.
        /// An unfocused editor sleeps between OS messages; posting WM_NULL (a no-op) to its
        /// windows ends that sleep. Safe from any thread. No-op off Windows.
        /// </summary>
        public static void WakeMainLoop()
        {
#if UNITY_EDITOR_WIN
            try { EnumWindows(PostNullToOwnWindows, IntPtr.Zero); }
            catch (Exception) { /* best effort: worst case the editor ticks on its own schedule */ }
#endif
        }

#if UNITY_EDITOR_WIN
        private const uint WM_NULL = 0x0000;
        private static readonly uint OwnPid = GetCurrentProcessId();
        // Static field keeps the delegate alive while native code holds it.
        private static readonly EnumWindowsProc PostNullToOwnWindows = (hWnd, _) =>
        {
            GetWindowThreadProcessId(hWnd, out var pid);
            if (pid == OwnPid) PostMessage(hWnd, WM_NULL, IntPtr.Zero, IntPtr.Zero);
            return true;
        };

        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
        [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc cb, IntPtr lParam);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
        [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
        [DllImport("kernel32.dll")] private static extern uint GetCurrentProcessId();
#endif
    }
}
