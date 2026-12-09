using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using Windows.Security.Credentials.UI;

namespace Arca
{
    /// <summary>
    /// Desbloqueio com a janela do próprio Windows: Windows Hello (PIN, digital, rosto) e,
    /// se o Hello não estiver configurado, a janela "Segurança do Windows" com a senha da conta.
    /// </summary>
    public static class Auth
    {
        public enum Outcome { Ok, Canceled, Failed }
        public static bool UsesHello { get; private set; } = true;

        const string Message = "Confirme que é você para abrir o Arca.";

        public static async Task<Outcome> UnlockAsync(IntPtr hwnd)
        {
            try
            {
                var avail = await UserConsentVerifier.CheckAvailabilityAsync();
                if (avail == UserConsentVerifierAvailability.Available)
                {
                    UsesHello = true;
                    var r = await UserConsentVerifierInterop.RequestVerificationForWindowAsync(hwnd, Message);
                    Log.Write("hello: " + r);
                    return r switch
                    {
                        UserConsentVerificationResult.Verified => Outcome.Ok,
                        UserConsentVerificationResult.Canceled => Outcome.Canceled,
                        _ => Outcome.Failed
                    };
                }
                Log.Write("hello indisponível: " + avail);
            }
            catch (Exception ex) { Log.Write("hello: " + ex.Message); }

            UsesHello = false;
            return await Task.Run(() => PasswordPrompt(hwnd));
        }

        // ---------------- "Segurança do Windows" com a senha da conta ----------------

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct CREDUI_INFO
        {
            public int cbSize;
            public IntPtr hwndParent;
            public string pszMessageText;
            public string pszCaptionText;
            public IntPtr hbmBanner;
        }

        [DllImport("credui.dll", CharSet = CharSet.Unicode)]
        static extern int CredUIPromptForWindowsCredentials(ref CREDUI_INFO info, int authError, ref uint authPackage,
            IntPtr inBuf, uint inSize, out IntPtr outBuf, out uint outSize, ref bool save, int flags);

        [DllImport("credui.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool CredUnPackAuthenticationBuffer(int flags, IntPtr buf, uint size, StringBuilder user, ref int userLen,
            StringBuilder domain, ref int domainLen, StringBuilder pass, ref int passLen);

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool LogonUser(string user, string domain, string pass, int type, int provider, out IntPtr token);

        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("ole32.dll")] static extern void CoTaskMemFree(IntPtr p);

        const int CREDUIWIN_ENUMERATE_CURRENT_USER = 0x200;

        static Outcome PasswordPrompt(IntPtr hwnd)
        {
            int error = 0;
            for (int attempt = 0; attempt < 5; attempt++)
            {
                var info = new CREDUI_INFO { cbSize = Marshal.SizeOf<CREDUI_INFO>(), hwndParent = hwnd, pszCaptionText = "Arca", pszMessageText = Message };
                uint pkg = 0; bool save = false;
                int rc = CredUIPromptForWindowsCredentials(ref info, error, ref pkg, IntPtr.Zero, 0, out var buf, out var size, ref save, CREDUIWIN_ENUMERATE_CURRENT_USER);
                if (rc == 1223) return Outcome.Canceled;
                if (rc != 0) { Log.Write("credui: " + rc); return Outcome.Failed; }
                var user = new StringBuilder(256); var dom = new StringBuilder(256); var pass = new StringBuilder(256);
                int ul = 256, dl = 256, pl = 256;
                bool ok = CredUnPackAuthenticationBuffer(1 /* CRED_PACK_PROTECTED_CREDENTIALS */, buf, size, user, ref ul, dom, ref dl, pass, ref pl);
                CoTaskMemFree(buf);
                if (!ok) { Log.Write("unpack: " + Marshal.GetLastWin32Error()); return Outcome.Failed; }
                string u = user.ToString(), d = dom.ToString();
                if (string.IsNullOrEmpty(d) && u.Contains('\\')) { var i = u.IndexOf('\\'); d = u.Substring(0, i); u = u.Substring(i + 1); }
                bool valid = LogonUser(u, string.IsNullOrEmpty(d) ? "." : d, pass.ToString(), 2 /* INTERACTIVE */, 0, out var tok)
                          || LogonUser(user.ToString(), null, pass.ToString(), 2, 0, out tok);
                pass.Clear();
                if (valid) { CloseHandle(tok); return Outcome.Ok; }
                error = Marshal.GetLastWin32Error();
                Log.Write("logon: " + error);
            }
            return Outcome.Failed;
        }
    }
}
