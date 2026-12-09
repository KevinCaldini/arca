using System;
using System.IO;

namespace Arca
{
    /// <summary>Registro simples em %LOCALAPPDATA%\Arca\log.txt (sem nomes de documentos).</summary>
    internal static class Log
    {
        static readonly object Gate = new();
        public static void Write(string msg)
        {
            try
            {
                lock (Gate)
                {
                    var path = Path.Combine(Store.DataDir, "log.txt");
                    Directory.CreateDirectory(Store.DataDir);
                    var fi = new FileInfo(path);
                    if (fi.Exists && fi.Length > 512 * 1024) fi.Delete();
                    File.AppendAllText(path, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  {msg}{Environment.NewLine}");
                }
            }
            catch { }
        }
    }
}
