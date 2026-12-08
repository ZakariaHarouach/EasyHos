using System;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32;

namespace EasyHos.Services
{
    public class SecurityService
    {
        private const string RegistryBasePath = @"Software\EasyHos\Auth";
        private const string EnvUserKey = "DEPLOYER_USERNAME";
        private const string EnvPassKey = "DEPLOYER_PASSWORD";
        private const int MaxAttempts = 3;
        private static readonly TimeSpan LockoutDuration = TimeSpan.FromHours(1);

        public string Encrypt(string plainText)
        {
            if (string.IsNullOrEmpty(plainText))
                return string.Empty;

            byte[] plainBytes = Encoding.UTF8.GetBytes(plainText);
            byte[] cipherBytes = ProtectedData.Protect(plainBytes, null, DataProtectionScope.CurrentUser);
            return Convert.ToBase64String(cipherBytes);
        }

        public string Decrypt(string cipherText)
        {
            if (string.IsNullOrEmpty(cipherText))
                return string.Empty;

            try
            {
                byte[] cipherBytes = Convert.FromBase64String(cipherText);
                byte[] plainBytes = ProtectedData.Unprotect(cipherBytes, null, DataProtectionScope.CurrentUser);
                return Encoding.UTF8.GetString(plainBytes);
            }
            catch
            {
                return string.Empty;
            }
        }

        public bool IsLockedOut(out TimeSpan remainingTime)
        {
            remainingTime = TimeSpan.Zero;

            using RegistryKey key = Registry.CurrentUser.CreateSubKey(RegistryBasePath);
            int attempts = Convert.ToInt32(key.GetValue("FailedAttempts", 0));
            string? lockoutStartStr = key.GetValue("LockoutTimestamp", string.Empty) as string;

            if (attempts >= MaxAttempts && !string.IsNullOrEmpty(lockoutStartStr))
            {
                if (DateTime.TryParse(lockoutStartStr, null, DateTimeStyles.RoundtripKind, out DateTime lockoutStart))
                {
                    TimeSpan elapsed = DateTime.UtcNow - lockoutStart;
                    if (elapsed < LockoutDuration)
                    {
                        remainingTime = LockoutDuration - elapsed;
                        return true;
                    }

                    ResetLockout();
                }
            }

            return false;
        }

        public bool ValidateLogin(string inputUser, string inputPass, out string statusMessage)
        {
            if (IsLockedOut(out TimeSpan remaining))
            {
                statusMessage = $"Account locked. Try again in {(int)remaining.TotalMinutes}m {remaining.Seconds}s.";
                return false;
            }

            string? expectedUser = Environment.GetEnvironmentVariable(EnvUserKey, EnvironmentVariableTarget.User)
                                ?? Environment.GetEnvironmentVariable(EnvUserKey, EnvironmentVariableTarget.Machine);
            string? storedPass = Environment.GetEnvironmentVariable(EnvPassKey, EnvironmentVariableTarget.User)
                              ?? Environment.GetEnvironmentVariable(EnvPassKey, EnvironmentVariableTarget.Machine);

            if (string.IsNullOrEmpty(expectedUser) || string.IsNullOrEmpty(storedPass))
            {
                statusMessage = "Environment variables DEPLOYER_USERNAME or DEPLOYER_PASSWORD are not configured.";
                return false;
            }

            bool userMatches = string.Equals(inputUser, expectedUser, StringComparison.Ordinal);
            bool passMatches = VerifyPassword(inputPass, storedPass);

            if (userMatches && passMatches)
            {
                ResetLockout();
                statusMessage = "Authenticated.";
                return true;
            }

            int currentAttempts = IncrementFailedAttempts();
            statusMessage = currentAttempts >= MaxAttempts
                ? "Maximum attempts reached. Locked out for 1 hour."
                : $"Invalid credentials. {MaxAttempts - currentAttempts} attempt(s) remaining.";

            return false;
        }

        private static bool VerifyPassword(string inputPassword, string storedValue)
        {
            // Expected installer format: sha256:<salt>:<64-char-hex-digest>
            if (storedValue.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase))
            {
                string[] parts = storedValue.Split(':');
                if (parts.Length != 3)
                    return false;

                string salt = parts[1];
                string expectedHex = parts[2].Trim().ToLowerInvariant();

                byte[] payloadBytes = Encoding.UTF8.GetBytes($"{salt}:{inputPassword}");
                byte[] hashBytes = SHA256.HashData(payloadBytes);
                string computedHex = Convert.ToHexString(hashBytes).ToLowerInvariant();

                if (computedHex.Length != expectedHex.Length)
                    return false;

                return CryptographicOperations.FixedTimeEquals(
                    Encoding.ASCII.GetBytes(computedHex),
                    Encoding.ASCII.GetBytes(expectedHex));
            }

            // Fallback for plain-text environment variables during local development
            return string.Equals(inputPassword, storedValue, StringComparison.Ordinal);
        }

        private int IncrementFailedAttempts()
        {
            using RegistryKey key = Registry.CurrentUser.CreateSubKey(RegistryBasePath);
            int attempts = Convert.ToInt32(key.GetValue("FailedAttempts", 0)) + 1;
            key.SetValue("FailedAttempts", attempts, RegistryValueKind.DWord);
            key.SetValue("LockoutTimestamp", DateTime.UtcNow.ToString("o"), RegistryValueKind.String);
            return attempts;
        }

        public void ResetLockout()
        {
            using RegistryKey key = Registry.CurrentUser.CreateSubKey(RegistryBasePath);
            key.SetValue("FailedAttempts", 0, RegistryValueKind.DWord);
            key.DeleteValue("LockoutTimestamp", false);
        }
    }
}