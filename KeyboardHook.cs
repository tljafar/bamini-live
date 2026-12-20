using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace BaminiLive
{
    /// <summary>
    /// Low-level Windows keyboard hook (WH_KEYBOARD_LL) + SendInput Unicode injector.
    /// Works system-wide across Adobe Illustrator, Photoshop, Chrome, Office, Notepad, etc.
    /// </summary>
    public class GlobalBaminiHook : IDisposable
    {
        private const int WH_KEYBOARD_LL = 13;
        private const int WM_KEYDOWN = 0x0100;
        private const int WM_SYSKEYDOWN = 0x0104;

        private const uint INPUT_KEYBOARD = 1;
        private const uint KEYEVENTF_KEYUP = 0x0002;
        private const uint KEYEVENTF_UNICODE = 0x0004;

        private const int VK_BACK = 0x08;
        private const int VK_SHIFT = 0x10;
        private const int VK_CONTROL = 0x11;
        private const int VK_MENU = 0x12; // Alt
        private const int VK_CAPITAL = 0x14;
        private const int VK_LWIN = 0x5B;
        private const int VK_RWIN = 0x5C;
        private const int VK_F9 = 0x78;
        private const int VK_B = 0x42;

        // Unique marker so we never re-intercept our own SendInput keystrokes
        private static readonly IntPtr InjectedTag = new IntPtr(0x42414D49); // "BAMI"

        private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

        private readonly LowLevelKeyboardProc _proc;
        private readonly BaminiEngine _engine;
        private IntPtr _hookId = IntPtr.Zero;
        private bool _enabled = true;

        public event Action<bool> EnabledChanged;

        public bool Enabled
        {
            get { return _enabled; }
            set
            {
                if (_enabled != value)
                {
                    _enabled = value;
                    _engine.Reset();
                    var handler = EnabledChanged;
                    if (handler != null) handler(_enabled);
                }
            }
        }

        public GlobalBaminiHook(BaminiEngine engine)
        {
            _engine = engine;
            _proc = HookCallback;
        }

        public void Install()
        {
            if (_hookId != IntPtr.Zero) return;
            using (var curProcess = Process.GetCurrentProcess())
            using (var curModule = curProcess.MainModule)
            {
                _hookId = SetWindowsHookEx(WH_KEYBOARD_LL, _proc, GetModuleHandle(curModule.ModuleName), 0);
            }
        }

        public void Uninstall()
        {
            if (_hookId != IntPtr.Zero)
            {
                UnhookWindowsHookEx(_hookId);
                _hookId = IntPtr.Zero;
            }
        }

        public void Dispose()
        {
            Uninstall();
        }

        private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0 && (wParam == (IntPtr)WM_KEYDOWN || wParam == (IntPtr)WM_SYSKEYDOWN))
            {
                var kb = (KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(KBDLLHOOKSTRUCT));

                // Ignore our own injected Unicode / Backspace events
                if (kb.dwExtraInfo == InjectedTag)
                {
                    return CallNextHookEx(_hookId, nCode, wParam, lParam);
                }

                int vk = (int)kb.vkCode;
                bool ctrl = IsKeyDown(VK_CONTROL);
                bool alt = IsKeyDown(VK_MENU);
                bool shift = IsKeyDown(VK_SHIFT);
                bool win = IsKeyDown(VK_LWIN) || IsKeyDown(VK_RWIN);

                // Global toggle hotkeys: F9 or Ctrl+Shift+B
                if ((vk == VK_F9 && !ctrl && !alt && !shift && !win) ||
                    (vk == VK_B && ctrl && shift && !alt && !win))
                {
                    Enabled = !Enabled;
                    return (IntPtr)1;
                }

                if (!_enabled)
                {
                    return CallNextHookEx(_hookId, nCode, wParam, lParam);
                }

                // Never interfere with shortcuts (Ctrl+C, Ctrl+Z, Alt+Tab, Win+...)
                if (ctrl || alt || win)
                {
                    _engine.Reset();
                    return CallNextHookEx(_hookId, nCode, wParam, lParam);
                }

                // Ignore pure modifier presses so they don't clear pending prefix
                if (IsModifierKey(vk))
                {
                    return CallNextHookEx(_hookId, nCode, wParam, lParam);
                }

                // Backspace handling
                if (vk == VK_BACK)
                {
                    var bsAction = _engine.ProcessBackspace();
                    if (bsAction.Handled)
                    {
                        return (IntPtr)1;
                    }
                    return CallNextHookEx(_hookId, nCode, wParam, lParam);
                }

                bool caps = (GetKeyState(VK_CAPITAL) & 0x0001) != 0;
                char mapped;
                if (!TryMapVkToUsChar(vk, shift, caps, out mapped))
                {
                    // Navigation keys (Arrows, Enter, Tab, Esc, Delete, etc.) reset state
                    _engine.Reset();
                    return CallNextHookEx(_hookId, nCode, wParam, lParam);
                }

                var action = _engine.ProcessChar(mapped);
                if (!action.Handled)
                {
                    return CallNextHookEx(_hookId, nCode, wParam, lParam);
                }

                SendEngineAction(action);
                return (IntPtr)1;
            }

            return CallNextHookEx(_hookId, nCode, wParam, lParam);
        }

        private static bool IsKeyDown(int vk)
        {
            return (GetAsyncKeyState(vk) & 0x8000) != 0;
        }

        private static bool IsModifierKey(int vk)
        {
            return vk == VK_SHIFT || vk == 0xA0 || vk == 0xA1 || // LShift, RShift
                   vk == VK_CONTROL || vk == 0xA2 || vk == 0xA3 ||
                   vk == VK_MENU || vk == 0xA4 || vk == 0xA5 ||
                   vk == VK_CAPITAL || vk == VK_LWIN || vk == VK_RWIN;
        }

        /// <summary>
        /// Deterministic US-QWERTY VK -> char mapping so Bamini keys behave identically
        /// regardless of the active Windows keyboard layout.
        /// </summary>
        private static bool TryMapVkToUsChar(int vk, bool shift, bool caps, out char result)
        {
            // Letters A-Z
            if (vk >= 0x41 && vk <= 0x5A)
            {
                bool upper = shift ^ caps;
                result = (char)(upper ? vk : (vk + 32));
                return true;
            }

            // Number row 0-9
            if (vk >= 0x30 && vk <= 0x39)
            {
                const string normalDigits = "0123456789";
                const string shiftDigits = ")!@#$%^&*(";
                int idx = vk - 0x30;
                result = shift ? shiftDigits[idx] : normalDigits[idx];
                return true;
            }

            // OEM keys (US QWERTY)
            switch (vk)
            {
                case 0xBA: result = shift ? ':' : ';'; return true; // ; :
                case 0xBB: result = shift ? '+' : '='; return true; // = +
                case 0xBC: result = shift ? '<' : ','; return true; // , <
                case 0xBD: result = shift ? '_' : '-'; return true; // - _
                case 0xBE: result = shift ? '>' : '.'; return true; // . >
                case 0xBF: result = shift ? '?' : '/'; return true; // / ?
                case 0xC0: result = shift ? '~' : '`'; return true; // ` ~
                case 0xDB: result = shift ? '{' : '['; return true; // [ {
                case 0xDC: result = shift ? '|' : '\\'; return true; // \ |
                case 0xDD: result = shift ? '}' : ']'; return true; // ] }
                case 0xDE: result = shift ? '"' : '\''; return true; // ' "
                default:
                    result = '\0';
                    return false;
            }
        }

        private static void SendEngineAction(EngineAction action)
        {
            var inputs = new List<INPUT>();

            for (int i = 0; i < action.Backspaces; i++)
            {
                inputs.Add(CreateVirtualKeyInput(VK_BACK, false));
                inputs.Add(CreateVirtualKeyInput(VK_BACK, true));
            }

            if (!string.IsNullOrEmpty(action.TextToSend))
            {
                foreach (char c in action.TextToSend)
                {
                    inputs.Add(CreateUnicodeInput(c, false));
                    inputs.Add(CreateUnicodeInput(c, true));
                }
            }

            if (inputs.Count > 0)
            {
                var arr = inputs.ToArray();
                SendInput((uint)arr.Length, arr, Marshal.SizeOf(typeof(INPUT)));
            }
        }

        private static INPUT CreateVirtualKeyInput(ushort vk, bool keyUp)
        {
            return new INPUT
            {
                type = INPUT_KEYBOARD,
                U = new InputUnion
                {
                    ki = new KEYBDINPUT
                    {
                        wVk = vk,
                        wScan = 0,
                        dwFlags = keyUp ? KEYEVENTF_KEYUP : 0,
                        time = 0,
                        dwExtraInfo = InjectedTag
                    }
                }
            };
        }

        private static INPUT CreateUnicodeInput(char ch, bool keyUp)
        {
            return new INPUT
            {
                type = INPUT_KEYBOARD,
                U = new InputUnion
                {
                    ki = new KEYBDINPUT
                    {
                        wVk = 0,
                        wScan = (ushort)ch,
                        dwFlags = KEYEVENTF_UNICODE | (keyUp ? KEYEVENTF_KEYUP : 0),
                        time = 0,
                        dwExtraInfo = InjectedTag
                    }
                }
            };
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct KBDLLHOOKSTRUCT
        {
            public uint vkCode;
            public uint scanCode;
            public uint flags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct INPUT
        {
            public uint type;
            public InputUnion U;
        }

        [StructLayout(LayoutKind.Explicit)]
        private struct InputUnion
        {
            [FieldOffset(0)] public MOUSEINPUT mi;
            [FieldOffset(0)] public KEYBDINPUT ki;
            [FieldOffset(0)] public HARDWAREINPUT hi;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MOUSEINPUT
        {
            public int dx;
            public int dy;
            public uint mouseData;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct KEYBDINPUT
        {
            public ushort wVk;
            public ushort wScan;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct HARDWAREINPUT
        {
            public uint uMsg;
            public ushort wParamL;
            public ushort wParamH;
        }

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool UnhookWindowsHookEx(IntPtr hhk);

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr GetModuleHandle(string lpModuleName);

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);

        [DllImport("user32.dll")]
        private static extern short GetKeyState(int nVirtKey);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);
    }
}
