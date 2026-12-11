using System;
using System.Runtime.InteropServices;
using System.Security.Principal;

namespace NHKService
{
    public class Impersonation : IDisposable
    {
        private WindowsImpersonationContext _impersonationContext;

        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        public static extern bool LogonUser(String lpszUsername, String lpszDomain, String lpszPassword,
            int dwLogonType, int dwLogonProvider, out IntPtr phToken);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto)]
        public extern static bool CloseHandle(IntPtr handle);

        private const int LOGON32_PROVIDER_DEFAULT = 0;
        private const int LOGON32_LOGON_INTERACTIVE = 2;
        private const int LOGON32_LOGON_NEW_CREDENTIALS = 9;

        public Impersonation(string domain, string username, string password)
        {
            IntPtr token = IntPtr.Zero;
            
            try
            {
                // Use LOGON32_LOGON_NEW_CREDENTIALS for network access
                bool returnValue = LogonUser(username, domain, password,
                    LOGON32_LOGON_NEW_CREDENTIALS, LOGON32_PROVIDER_DEFAULT, out token);

                if (!returnValue)
                {
                    int error = Marshal.GetLastWin32Error();
                    throw new System.ComponentModel.Win32Exception(error, 
                        $"LogonUser failed with error code: {error}");
                }

                WindowsIdentity newId = new WindowsIdentity(token);
                _impersonationContext = newId.Impersonate();
            }
            catch
            {
                if (token != IntPtr.Zero)
                    CloseHandle(token);
                throw;
            }
            finally
            {
                if (token != IntPtr.Zero)
                    CloseHandle(token);
            }
        }

        public void Dispose()
        {
            if (_impersonationContext != null)
            {
                _impersonationContext.Undo();
                _impersonationContext.Dispose();
                _impersonationContext = null;
            }
        }
    }
}
