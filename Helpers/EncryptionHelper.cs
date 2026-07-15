using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace DTG360.Helpers
{
    public static class EncryptionHelper
    {
        // Hardcoded key and IV for local offline encryption.
        // In a real app this could be derived from DPAPI or a user-specific token.
        // Here we use a static AES key to encrypt the offline files securely against basic tampering.
        private static readonly byte[] Key = Encoding.UTF8.GetBytes("DTG360OfflineSyncKey1234567890!!");
        private static readonly byte[] IV = Encoding.UTF8.GetBytes("DTG360OfflineIV!");

        public static void EncryptFile(string inputFile, string outputFile)
        {
            using Aes aes = Aes.Create();
            aes.Key = Key;
            aes.IV = IV;

            using FileStream fsOut = new FileStream(outputFile, FileMode.Create);
            using CryptoStream cs = new CryptoStream(fsOut, aes.CreateEncryptor(), CryptoStreamMode.Write);
            using FileStream fsIn = new FileStream(inputFile, FileMode.Open);

            fsIn.CopyTo(cs);
        }

        public static byte[] DecryptFileToMemory(string inputFile)
        {
            using Aes aes = Aes.Create();
            aes.Key = Key;
            aes.IV = IV;

            using FileStream fsIn = new FileStream(inputFile, FileMode.Open);
            using CryptoStream cs = new CryptoStream(fsIn, aes.CreateDecryptor(), CryptoStreamMode.Read);
            using MemoryStream msOut = new MemoryStream();

            cs.CopyTo(msOut);
            return msOut.ToArray();
        }
    }
}

