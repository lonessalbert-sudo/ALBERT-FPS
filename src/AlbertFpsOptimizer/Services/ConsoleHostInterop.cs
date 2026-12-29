using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace AlbertFpsOptimizer.Services;

public static class ConsoleHostInterop
{
    private const int STD_OUTPUT_HANDLE = -11;
    private const uint ENABLE_PROCESSED_OUTPUT = 0x0001;
    private const uint ENABLE_VIRTUAL_TERMINAL_PROCESSING = 0x0004;

    private const uint WM_SETICON = 0x0080;
    private static readonly IntPtr ICON_SMALL = new(0);
    private static readonly IntPtr ICON_BIG = new(1);

    private const uint IMAGE_ICON = 1;
    private const uint LR_LOADFROMFILE = 0x0010;
    private const uint LR_DEFAULTSIZE = 0x0040;

    private const int DWMWA_USE_IMMERSIVE_DARK_MODE_OLD = 19;
    private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
    private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
    private const int DWMWA_CAPTION_COLOR = 35;
    private const int DWMWA_TEXT_COLOR = 36;
    private const int DWMWCP_ROUND = 2;

    private static IntPtr _hIconLarge = IntPtr.Zero;
    private static IntPtr _hIconSmall = IntPtr.Zero;

    public static bool IsVirtualTerminalEnabled { get; private set; }

    public static void InitializeGitBashConsoleTheme(string windowTitle)
    {
        try
        {
            var utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
            Console.InputEncoding = utf8NoBom;
            Console.OutputEncoding = utf8NoBom;
        }
        catch
        {
            // Degradação segura caso handle esteja redirecionado
        }

        IsVirtualTerminalEnabled = TryEnableVirtualTerminalProcessing();
        TryApplySolidBlackPalette();
        TryApplyDarkWindowChromeAndIcon();
        SetWindowTitle(windowTitle);

        try
        {
            Console.BackgroundColor = ConsoleColor.Black;
            Console.ForegroundColor = ConsoleColor.Gray;

            if (IsVirtualTerminalEnabled && !Console.IsOutputRedirected)
            {
                // Define fundo #000000 sólido também em hosts modernos compatíveis com OSC 11 (Windows Terminal)
                Console.Out.Write("\x1b]11;rgb:00/00/00\x07\x1b[48;2;0;0;0m\x1b[2J\x1b[H");
            }
            else if (!Console.IsOutputRedirected)
            {
                Console.Clear();
            }
        }
        catch
        {
            // Ignora quando stdout está redirecionado em pipes
        }
    }

    public static void SetWindowTitle(string title)
    {
        try
        {
            if (!Console.IsOutputRedirected)
            {
                Console.Title = title;
            }
        }
        catch { }
    }

    public static string FormatGitBashPosixPath(string? windowsPath)
    {
        if (string.IsNullOrWhiteSpace(windowsPath))
        {
            return "/c";
        }

        string normalized = windowsPath.Trim().Replace('\\', '/');
        if (normalized.Length >= 2 && char.IsLetter(normalized[0]) && normalized[1] == ':')
        {
            char drive = char.ToLowerInvariant(normalized[0]);
            string rest = normalized.Length > 2 ? normalized[2..] : "/";
            if (!rest.StartsWith('/')) rest = "/" + rest;
            return $"/{drive}{rest}";
        }

        return normalized;
    }

    public static void ResetAndCleanupConsole()
    {
        try
        {
            if (!Console.IsOutputRedirected)
            {
                if (IsVirtualTerminalEnabled)
                {
                    Console.Out.Write("\x1b[?25h\x1b[0m\x1b]111\x07");
                }
                Console.ResetColor();
            }
        }
        catch { }

        if (_hIconSmall != IntPtr.Zero)
        {
            DestroyIcon(_hIconSmall);
            _hIconSmall = IntPtr.Zero;
        }

        if (_hIconLarge != IntPtr.Zero)
        {
            DestroyIcon(_hIconLarge);
            _hIconLarge = IntPtr.Zero;
        }
    }

    /// <summary>
    /// Abre o seletor nativo do Windows Explorer via API Win32 comdlg32.dll (GetOpenFileNameW) em thread STA,
    /// sem depender de WPF ou Windows Forms.
    /// </summary>
    public static string? ShowNativeOpenExeDialog(string initialDirectory, string title)
    {
        string? selectedFile = null;

        var staThread = new Thread(() =>
        {
            const int maxChars = 2048;
            IntPtr fileBuffer = Marshal.AllocHGlobal(maxChars * sizeof(char));
            try
            {
                // Inicializa buffer com zero
                Marshal.WriteInt16(fileBuffer, 0, 0);

                var ofn = new OPENFILENAMEW
                {
                    lStructSize = Marshal.SizeOf<OPENFILENAMEW>(),
                    hwndOwner = GetConsoleWindow(),
                    lpstrFilter = "Cliente Oficial Roblox (RobloxPlayerBeta.exe)\0RobloxPlayerBeta.exe\0Executaveis (*.exe)\0*.exe\0\0",
                    lpstrFile = fileBuffer,
                    nMaxFile = maxChars,
                    lpstrInitialDir = Directory.Exists(initialDirectory) ? initialDirectory : Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    lpstrTitle = title,
                    Flags = 0x00080000 | 0x00001000 | 0x00000800 | 0x00000008 // OFN_EXPLORER | OFN_FILEMUSTEXIST | OFN_PATHMUSTEXIST | OFN_NOCHANGEDIR
                };

                if (GetOpenFileNameW(ref ofn))
                {
                    selectedFile = Marshal.PtrToStringUni(fileBuffer);
                }
            }
            catch
            {
                selectedFile = null;
            }
            finally
            {
                Marshal.FreeHGlobal(fileBuffer);
            }
        });

        staThread.SetApartmentState(ApartmentState.STA);
        staThread.IsBackground = true;
        staThread.Start();
        staThread.Join();

        return selectedFile;
    }

    private static bool TryEnableVirtualTerminalProcessing()
    {
        try
        {
            IntPtr hOut = GetStdHandle(STD_OUTPUT_HANDLE);
            if (hOut == IntPtr.Zero || hOut == new IntPtr(-1))
            {
                return false;
            }

            if (!GetConsoleMode(hOut, out uint mode))
            {
                return false;
            }

            uint targetMode = mode | ENABLE_PROCESSED_OUTPUT | ENABLE_VIRTUAL_TERMINAL_PROCESSING;
            return SetConsoleMode(hOut, targetMode);
        }
        catch
        {
            return false;
        }
    }

    private static void TryApplySolidBlackPalette()
    {
        try
        {
            IntPtr hOut = GetStdHandle(STD_OUTPUT_HANDLE);
            if (hOut == IntPtr.Zero || hOut == new IntPtr(-1)) return;

            var info = new CONSOLE_SCREEN_BUFFER_INFOEX
            {
                cbSize = (uint)Marshal.SizeOf<CONSOLE_SCREEN_BUFFER_INFOEX>()
            };

            if (!GetConsoleScreenBufferInfoEx(hOut, ref info)) return;

            // Garante preto sólido #000000 real (substituindo o cinza #0C0C0C padrão do tema Campbell do conhost)
            info.Color0 = 0x00000000;
            info.srWindow.Right += 1;
            info.srWindow.Bottom += 1;

            SetConsoleScreenBufferInfoEx(hOut, ref info);
        }
        catch
        {
            // Ignora silenciosamente em hosts que não expõem BufferInfoEx
        }
    }

    private static void TryApplyDarkWindowChromeAndIcon()
    {
        try
        {
            IntPtr hwnd = GetConsoleWindow();
            if (hwnd == IntPtr.Zero) return;

            // 1. Barra de título escura nativa do Windows 10/11 + cantos arredondados no Windows 11
            try
            {
                int darkMode = 1;
                int hr = DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref darkMode, sizeof(int));
                if (hr != 0)
                {
                    DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE_OLD, ref darkMode, sizeof(int));
                }

                if (Environment.OSVersion.Version.Build >= 22000)
                {
                    int roundPref = DWMWCP_ROUND;
                    DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref roundPref, sizeof(int));

                    int captionColor = 0x00202020; // #202020 estilo barra superior escura Git Bash no Windows 11
                    DwmSetWindowAttribute(hwnd, DWMWA_CAPTION_COLOR, ref captionColor, sizeof(int));

                    int textColor = 0x00EAEAEA;
                    DwmSetWindowAttribute(hwnd, DWMWA_TEXT_COLOR, ref textColor, sizeof(int));
                }
            }
            catch
            {
                // Degradação limpa caso DWM esteja indisponível
            }

            // 2. Aplica o ícone oficial ALBERT FPS.ico embutido no PE (.exe) diretamente à janela do Console
            try
            {
                string? exePath = Environment.ProcessPath;
                if (!string.IsNullOrWhiteSpace(exePath) &&
                    !Path.GetFileName(exePath).Equals("dotnet.exe", StringComparison.OrdinalIgnoreCase) &&
                    File.Exists(exePath))
                {
                    uint extracted = ExtractIconExW(exePath, 0, out _hIconLarge, out _hIconSmall, 1);
                    if (extracted == 0)
                    {
                        TryLoadFallbackIcoFromDisk();
                    }
                }
                else
                {
                    TryLoadFallbackIcoFromDisk();
                }

                if (_hIconSmall != IntPtr.Zero)
                {
                    SendMessageW(hwnd, WM_SETICON, ICON_SMALL, _hIconSmall);
                }
                if (_hIconLarge != IntPtr.Zero)
                {
                    SendMessageW(hwnd, WM_SETICON, ICON_BIG, _hIconLarge);
                }
            }
            catch
            {
                // Mantém ícone padrão do processo caso o host seja Windows Terminal externo
            }
        }
        catch { }
    }

    private static void TryLoadFallbackIcoFromDisk()
    {
        string[] candidates =
        [
            Path.Combine(AppContext.BaseDirectory, "ALBERT FPS.ico"),
            Path.Combine(AppContext.BaseDirectory, "Assets", "ALBERT FPS.ico"),
            Path.Combine(Environment.CurrentDirectory, "ALBERT FPS.ico")
        ];

        foreach (string ico in candidates)
        {
            if (!File.Exists(ico)) continue;
            _hIconSmall = LoadImageW(IntPtr.Zero, ico, IMAGE_ICON, 16, 16, LR_LOADFROMFILE);
            _hIconLarge = LoadImageW(IntPtr.Zero, ico, IMAGE_ICON, 32, 32, LR_LOADFROMFILE | LR_DEFAULTSIZE);
            if (_hIconSmall != IntPtr.Zero || _hIconLarge != IntPtr.Zero)
            {
                break;
            }
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct COORD
    {
        public short X;
        public short Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SMALL_RECT
    {
        public short Left;
        public short Top;
        public short Right;
        public short Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct CONSOLE_SCREEN_BUFFER_INFOEX
    {
        public uint cbSize;
        public COORD dwSize;
        public COORD dwCursorPosition;
        public ushort wAttributes;
        public SMALL_RECT srWindow;
        public COORD dwMaximumWindowSize;
        public ushort wPopupAttributes;
        public int bFullscreenSupported;
        public uint Color0;
        public uint Color1;
        public uint Color2;
        public uint Color3;
        public uint Color4;
        public uint Color5;
        public uint Color6;
        public uint Color7;
        public uint Color8;
        public uint Color9;
        public uint Color10;
        public uint Color11;
        public uint Color12;
        public uint Color13;
        public uint Color14;
        public uint Color15;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct OPENFILENAMEW
    {
        public int lStructSize;
        public IntPtr hwndOwner;
        public IntPtr hInstance;
        public string? lpstrFilter;
        public IntPtr lpstrCustomFilter;
        public int nMaxCustFilter;
        public int nFilterIndex;
        public IntPtr lpstrFile;
        public int nMaxFile;
        public IntPtr lpstrFileTitle;
        public int nMaxFileTitle;
        public string? lpstrInitialDir;
        public string? lpstrTitle;
        public int Flags;
        public short nFileOffset;
        public short nFileExtension;
        public string? lpstrDefExt;
        public IntPtr lCustData;
        public IntPtr lpfnHook;
        public string? lpTemplateName;
        public IntPtr pvReserved;
        public int dwReserved;
        public int FlagsEx;
    }

    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern IntPtr GetConsoleWindow();

    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern IntPtr GetStdHandle(int nStdHandle);

    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetConsoleMode(IntPtr hConsoleHandle, out uint lpMode);

    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetConsoleMode(IntPtr hConsoleHandle, uint dwMode);

    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetConsoleScreenBufferInfoEx(IntPtr hConsoleOutput, ref CONSOLE_SCREEN_BUFFER_INFOEX lpConsoleScreenBufferInfoEx);

    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetConsoleScreenBufferInfoEx(IntPtr hConsoleOutput, ref CONSOLE_SCREEN_BUFFER_INFOEX lpConsoleScreenBufferInfoEx);

    [DllImport("dwmapi.dll", ExactSpelling = true)]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int dwAttribute, ref int pvAttribute, int cbAttribute);

    [DllImport("shell32.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern uint ExtractIconExW(string lpszFile, int nIconIndex, out IntPtr phiconLarge, out IntPtr phiconSmall, uint nIcons);

    [DllImport("user32.dll", ExactSpelling = true, CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr LoadImageW(IntPtr hInst, string lpszName, uint uType, int cxDesired, int cyDesired, uint fuLoad);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern IntPtr SendMessageW(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr hIcon);

    [DllImport("comdlg32.dll", ExactSpelling = true, CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetOpenFileNameW(ref OPENFILENAMEW lpofn);
}
