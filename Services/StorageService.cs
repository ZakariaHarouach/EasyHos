using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Microsoft.Win32;
using EasyHos.Models;

namespace EasyHos.Services
{
    public class StorageService
    {
        private const string HostsRegPath = @"Software\EasyHos\Hosts";
        private const string GitRegPath = @"Software\EasyHos\GitCredentials";
        private const string PresetsRegPath = @"Software\EasyHos\Presets";

        private readonly SecurityService _security;
        private readonly string _phpFilePath;
        private readonly string _composerFilePath;

        public StorageService(SecurityService security)
        {
            _security = security;
            string dataDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "EasyHos");

            Directory.CreateDirectory(dataDirectory);

            _phpFilePath = Path.Combine(dataDirectory, "php_paths.txt");
            _composerFilePath = Path.Combine(dataDirectory, "composer_paths.txt");

            EnsurePathFilesExist();
        }

        #region Hosts CRUD (Registry)

        public List<HostProfile> GetAllHosts()
        {
            var list = new List<HostProfile>();
            using RegistryKey root = Registry.CurrentUser.CreateSubKey(HostsRegPath);
            foreach (string id in root.GetSubKeyNames())
            {
                using RegistryKey? sub = root.OpenSubKey(id);
                if (sub == null) continue;

                list.Add(new HostProfile
                {
                    Id = id,
                    HostName = sub.GetValue("HostName", string.Empty) as string ?? string.Empty,
                    SshUsername = _security.Decrypt(sub.GetValue("SshUsername", string.Empty) as string ?? string.Empty),
                    SshPassword = _security.Decrypt(sub.GetValue("SshPassword", string.Empty) as string ?? string.Empty)
                });
            }
            return list;
        }

        public void SaveHost(HostProfile host)
        {
            using RegistryKey root = Registry.CurrentUser.CreateSubKey(HostsRegPath);
            using RegistryKey sub = root.CreateSubKey(host.Id);
            sub.SetValue("HostName", host.HostName, RegistryValueKind.String);
            sub.SetValue("SshUsername", _security.Encrypt(host.SshUsername), RegistryValueKind.String);
            sub.SetValue("SshPassword", _security.Encrypt(host.SshPassword), RegistryValueKind.String);
        }

        public void DeleteHost(string id)
        {
            using RegistryKey root = Registry.CurrentUser.CreateSubKey(HostsRegPath);
            root.DeleteSubKeyTree(id, false);
        }

        #endregion

        #region Git Credentials CRUD (Registry)

        public List<GitCredentialProfile> GetAllGitCredentials()
        {
            var list = new List<GitCredentialProfile>();
            using RegistryKey root = Registry.CurrentUser.CreateSubKey(GitRegPath);
            foreach (string id in root.GetSubKeyNames())
            {
                using RegistryKey? sub = root.OpenSubKey(id);
                if (sub == null) continue;

                list.Add(new GitCredentialProfile
                {
                    Id = id,
                    ProfileName = sub.GetValue("ProfileName", string.Empty) as string ?? string.Empty,
                    GitUsername = _security.Decrypt(sub.GetValue("GitUsername", string.Empty) as string ?? string.Empty),
                    AccessToken = _security.Decrypt(sub.GetValue("AccessToken", string.Empty) as string ?? string.Empty)
                });
            }
            return list;
        }

        public void SaveGitCredential(GitCredentialProfile cred)
        {
            using RegistryKey root = Registry.CurrentUser.CreateSubKey(GitRegPath);
            using RegistryKey sub = root.CreateSubKey(cred.Id);
            sub.SetValue("ProfileName", cred.ProfileName, RegistryValueKind.String);
            sub.SetValue("GitUsername", _security.Encrypt(cred.GitUsername), RegistryValueKind.String);
            sub.SetValue("AccessToken", _security.Encrypt(cred.AccessToken), RegistryValueKind.String);
        }

        public void DeleteGitCredential(string id)
        {
            using RegistryKey root = Registry.CurrentUser.CreateSubKey(GitRegPath);
            root.DeleteSubKeyTree(id, false);
        }

        #endregion

        #region PHP & Composer Text Files

        private void EnsurePathFilesExist()
        {
            if (!File.Exists(_phpFilePath))
            {
                File.WriteAllLines(_phpFilePath, new[]
                {
                    "php",
                    "/opt/alt/php84/usr/bin/php",
                    "/opt/alt/php83/usr/bin/php",
                    "/opt/alt/php82/usr/bin/php"
                });
            }

            if (!File.Exists(_composerFilePath))
            {
                File.WriteAllLines(_composerFilePath, new[]
                {
                    "composer",
                    "/usr/local/bin/composer",
                    "/opt/alt/php84/usr/bin/php /usr/local/bin/composer"
                });
            }
        }

        public List<string> GetPhpPaths()
        {
            EnsurePathFilesExist();
            return File.ReadAllLines(_phpFilePath)
                .Where(l => !string.IsNullOrWhiteSpace(l))
                .Select(l => l.Trim())
                .Distinct()
                .ToList();
        }

        public void AddPhpPathIfNew(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return;
            var paths = GetPhpPaths();
            if (!paths.Contains(path.Trim()))
            {
                File.AppendAllLines(_phpFilePath, new[] { path.Trim() });
            }
        }

        public List<string> GetComposerPaths()
        {
            EnsurePathFilesExist();
            return File.ReadAllLines(_composerFilePath)
                .Where(l => !string.IsNullOrWhiteSpace(l))
                .Select(l => l.Trim())
                .Distinct()
                .ToList();
        }

        public void AddComposerPathIfNew(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return;
            var paths = GetComposerPaths();
            if (!paths.Contains(path.Trim()))
            {
                File.AppendAllLines(_composerFilePath, new[] { path.Trim() });
            }
        }

        #endregion

        #region Command Presets & Encrypted Backup

        public List<CommandPreset> GetPresets()
        {
            var presets = new List<CommandPreset>();
            using RegistryKey root = Registry.CurrentUser.CreateSubKey(PresetsRegPath);
            foreach (string name in root.GetValueNames())
            {
                string raw = root.GetValue(name, string.Empty) as string ?? string.Empty;
                var lines = raw.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries).ToList();
                presets.Add(new CommandPreset { Name = name, Commands = lines });
            }
            return presets;
        }

        public void SavePreset(CommandPreset preset)
        {
            using RegistryKey root = Registry.CurrentUser.CreateSubKey(PresetsRegPath);
            root.SetValue(preset.Name, string.Join("\n", preset.Commands), RegistryValueKind.String);
        }

        public void ExportEncryptedBackup(string destinationFile)
        {
            var payload = new BackupPayload
            {
                Hosts = GetAllHosts(),
                GitCredentials = GetAllGitCredentials(),
                PhpPaths = GetPhpPaths(),
                ComposerPaths = GetComposerPaths(),
                Presets = GetPresets()
            };

            string json = JsonSerializer.Serialize(payload);
            string encrypted = _security.Encrypt(json);
            File.WriteAllText(destinationFile, encrypted);
        }

        public void ImportEncryptedBackup(string sourceFile)
        {
            string encrypted = File.ReadAllText(sourceFile);
            string json = _security.Decrypt(encrypted);
            if (string.IsNullOrEmpty(json))
                throw new InvalidOperationException("Unable to decrypt backup file. Ensure it was exported under this Windows user account.");

            var payload = JsonSerializer.Deserialize<BackupPayload>(json);
            if (payload == null)
                throw new InvalidOperationException("Backup file is empty or corrupted.");

            foreach (var h in payload.Hosts) SaveHost(h);
            foreach (var g in payload.GitCredentials) SaveGitCredential(g);
            foreach (var p in payload.PhpPaths) AddPhpPathIfNew(p);
            foreach (var c in payload.ComposerPaths) AddComposerPathIfNew(c);
            foreach (var pr in payload.Presets) SavePreset(pr);
        }

        private class BackupPayload
        {
            public List<HostProfile> Hosts { get; set; } = new List<HostProfile>();
            public List<GitCredentialProfile> GitCredentials { get; set; } = new List<GitCredentialProfile>();
            public List<string> PhpPaths { get; set; } = new List<string>();
            public List<string> ComposerPaths { get; set; } = new List<string>();
            public List<CommandPreset> Presets { get; set; } = new List<CommandPreset>();
        }

        #endregion
    }
}