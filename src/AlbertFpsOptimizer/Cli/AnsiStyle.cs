using System.Text;
using AlbertFpsOptimizer.Services;

namespace AlbertFpsOptimizer.Cli;

/// <summary>
/// Renderizador ANSI/VT100 leve com fallback seguro para ConsoleColor quando VT100 não estiver disponível.
/// Paleta calibrada fielmente no padrão Git Bash (mintty xterm escuro #000000).
/// </summary>
public static class AnsiStyle
{
    public static bool Vt => ConsoleHostInterop.IsVirtualTerminalEnabled;

    // Paleta Git Bash (mintty dark)
    public static string Reset => Vt ? "\x1b[0m" : string.Empty;
    public static string Green => Vt ? "\x1b[38;2;38;198;64m" : string.Empty;      // usuario@HOST
    public static string Purple => Vt ? "\x1b[38;2;180;82;232m" : string.Empty;     // ALBERT-FPS (tag estilo MINGW64)
    public static string Yellow => Vt ? "\x1b[38;2;229;192;64m" : string.Empty;     // ~ (caminho/contexto)
    public static string Cyan => Vt ? "\x1b[38;2;56;189;248m" : string.Empty;       // comandos / chaves
    public static string Red => Vt ? "\x1b[38;2;248;113;113m" : string.Empty;       // erros / alertas críticos
    public static string White => Vt ? "\x1b[38;2;242;244;248m" : string.Empty;     // texto principal nítido
    public static string Muted => Vt ? "\x1b[38;2;138;150;168m" : string.Empty;     // metadados discretos

    public static void WriteBuffered(StringBuilder sb)
    {
        Console.Out.Write(sb.ToString());
    }

    public static void WriteGitBashPrompt(string userHost, string projectTag, string contextPath)
    {
        if (Vt)
        {
            // Linha 1: usuario@HOST ALBERT-FPS ~
            // Linha 2: $ 
            Console.Out.Write($"\n{Green}{userHost} {Purple}{projectTag} {Yellow}{contextPath}{Reset}\n{White}${Reset} ");
        }
        else
        {
            Console.WriteLine();
            WriteFallback(userHost + " ", ConsoleColor.Green);
            WriteFallback(projectTag + " ", ConsoleColor.Magenta);
            WriteFallback(contextPath, ConsoleColor.Yellow);
            Console.WriteLine();
            WriteFallback("$ ", ConsoleColor.White);
        }
    }

    public static void WriteInlineProgress(int percent, string message)
    {
        int clamped = Math.Clamp(percent, 0, 100);
        const int width = 24;
        int filled = (int)Math.Round((clamped / 100.0) * width);
        string bar = new string('#', filled) + new string('-', width - filled);

        if (Vt && !Console.IsOutputRedirected)
        {
            string color = clamped >= 100 ? Green : Purple;
            Console.Out.Write($"\r\x1b[2K  {Cyan}[{clamped,3}%]{Reset} {color}[{bar}]{Reset} {Muted}{message}{Reset}");
            if (clamped >= 100)
            {
                Console.Out.WriteLine();
            }
        }
        else if (clamped >= 100)
        {
            Console.WriteLine($"  [{clamped,3}%] {message}");
        }
    }

    public static void ClearInlineProgress()
    {
        if (Vt && !Console.IsOutputRedirected)
        {
            Console.Out.Write("\r\x1b[2K");
        }
    }

    private static void WriteFallback(string text, ConsoleColor color)
    {
        ConsoleColor prev = Console.ForegroundColor;
        Console.ForegroundColor = color;
        Console.Write(text);
        Console.ForegroundColor = prev;
    }
}
