#if UNITY_EDITOR_WIN || (UNITY_STANDALONE_WIN && !UNITY_EDITOR)
using System;
using System.Runtime.InteropServices;
using System.Text;

namespace EvacAI.Auth
{
    internal static class WindowsPinKdf
    {
        [DllImport("bcrypt.dll", CharSet=CharSet.Unicode, ExactSpelling=true)]
        static extern int BCryptOpenAlgorithmProvider(out IntPtr handle,string algorithm,string provider,uint flags);
        [DllImport("bcrypt.dll")]
        static extern int BCryptDeriveKeyPBKDF2(IntPtr handle,byte[] password,int passwordSize,
            byte[] salt,int saltSize,ulong iterations,[Out] byte[] key,int keySize,uint flags);
        [DllImport("bcrypt.dll")]
        static extern int BCryptCloseAlgorithmProvider(IntPtr handle,uint flags);

        internal static byte[] Derive(string pin,byte[] salt,int iterations,int length)
        {
            const uint Hmac=8;
            IntPtr handle;
            if(BCryptOpenAlgorithmProvider(out handle,"SHA256",null,Hmac)!=0) return null;
            var password=Encoding.UTF8.GetBytes(pin);
            var key=new byte[length];
            try
            {
                if(BCryptDeriveKeyPBKDF2(handle,password,password.Length,salt,salt.Length,
                    (ulong)iterations,key,length,0)==0) return key;
                Array.Clear(key,0,key.Length);
                return null;
            }
            finally
            {
                Array.Clear(password,0,password.Length);
                BCryptCloseAlgorithmProvider(handle,0);
            }
        }
    }
}
#endif
