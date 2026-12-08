using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Renci.SshNet;
using Renci.SshNet.Sftp;
using EasyHos.Models;

namespace EasyHos.Services
{
    public class RemoteItem
    {
        public string Name { get; set; } = string.Empty;
        public string FullPath { get; set; } = string.Empty;
        public bool IsDirectory { get; set; }
        public long Size { get; set; }
        public DateTime LastWriteTime { get; set; }
    }

    public class SshDeploymentService : IDisposable
    {
        private readonly HostProfile _host;
        private SshClient? _sshClient;
        private SftpClient? _sftpClient;

        public string DomainsRootPath { get; private set; } = string.Empty;
        public bool IsConnected => _sshClient is { IsConnected: true } && _sftpClient is { IsConnected: true };

        public SshDeploymentService(HostProfile host)
        {
            _host = host;
        }

        public async Task ConnectAsync(Action<string>? onLog = null)
        {
            await Task.Run(() =>
            {
                string cleanHost = _host.GetCleanHost();
                int port = _host.GetPort();
                string cleanUser = _host.GetCleanUsername();

                onLog?.Invoke($"[SSH] Connecting to {cleanUser}@{cleanHost}:{port}...");

                var connInfo = new ConnectionInfo(
                    cleanHost,
                    port,
                    cleanUser,
                    new PasswordAuthenticationMethod(cleanUser, _host.SshPassword))
                {
                    Timeout = TimeSpan.FromSeconds(20)
                };

                _sshClient = new SshClient(connInfo);
                _sshClient.Connect();

                _sftpClient = new SftpClient(connInfo);
                _sftpClient.Connect();

                string homeDir = NormalizePath(_sftpClient.WorkingDirectory);
                string candidateDomains = CombineRemotePath(homeDir, "domains");

                if (_sftpClient.Exists(candidateDomains))
                {
                    DomainsRootPath = candidateDomains;
                }
                else if (_sftpClient.Exists($"/home/{cleanUser}/domains"))
                {
                    DomainsRootPath = $"/home/{cleanUser}/domains";
                }
                else
                {
                    DomainsRootPath = homeDir;
                    onLog?.Invoke($"[WARN] 'domains' folder not found under {homeDir}. Defaulting to {homeDir}.");
                }

                onLog?.Invoke($"[SSH] Connected. Root scoped to: {DomainsRootPath}");
            });
        }

        /// <summary>
        /// Returns true only when the path is inside a specific domain subfolder
        /// (e.g., /home/u000000000/domains/example.com or deeper), never at /domains itself.
        /// </summary>
        public bool IsInsideDomainSubtree(string remotePath)
        {
            string normalizedTarget = NormalizePath(remotePath);
            string normalizedRoot = NormalizePath(DomainsRootPath);

            if (string.IsNullOrEmpty(normalizedRoot) || normalizedTarget.Equals(normalizedRoot, StringComparison.Ordinal))
                return false;

            return normalizedTarget.StartsWith(normalizedRoot + "/", StringComparison.Ordinal);
        }

        public async Task<List<RemoteItem>> ListDirectoryAsync(string remotePath)
        {
            EnsureConnected();
            string target = NormalizePath(remotePath);

            return await Task.Run(() =>
            {
                var entries = _sftpClient!.ListDirectory(target);
                return entries
                    .Where(f => f.Name != "." && f.Name != "..")
                    .Select(f => new RemoteItem
                    {
                        Name = f.Name,
                        FullPath = NormalizePath(f.FullName),
                        IsDirectory = f.IsDirectory,
                        Size = f.Length,
                        LastWriteTime = f.LastWriteTime
                    })
                    .OrderByDescending(x => x.IsDirectory)
                    .ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
                    .ToList();
            });
        }

        public async Task<List<RemoteItem>> SearchRemoteItemsAsync(
            string basePath,
            string query,
            int maxDepth = 6,
            CancellationToken cancellationToken = default)
        {
            EnsureConnected();
            string normBase = NormalizePath(basePath);
            string trimmedQuery = query.Trim();

            if (string.IsNullOrWhiteSpace(trimmedQuery))
                return new List<RemoteItem>();

            // POSIX-compatible find across subdirectories, capped at 200 matches for speed
            string pattern = $"*{trimmedQuery}*";
            string cmd = $"find {EscapeShellArg(normBase)} -mindepth 1 -maxdepth {maxDepth} -iname {EscapeShellArg(pattern)} 2>/dev/null " +
                         "| head -n 200 | while IFS= read -r p; do [ -d \"$p\" ] && echo \"d|$p\" || echo \"f|$p\"; done";

            var (exitCode, output, _) = await RunCommandAsync(cmd, null, cancellationToken);
            var results = new List<RemoteItem>();

            if (string.IsNullOrWhiteSpace(output))
                return results;

            string[] lines = output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string line in lines)
            {
                int sep = line.IndexOf('|');
                if (sep <= 0) continue;

                bool isDir = line[0] == 'd';
                string fullPath = NormalizePath(line.Substring(sep + 1));
                string name = fullPath.Substring(fullPath.LastIndexOf('/') + 1);

                if (name == "." || name == "..")
                    continue;

                results.Add(new RemoteItem
                {
                    Name = name,
                    FullPath = fullPath,
                    IsDirectory = isDir,
                    Size = 0,
                    LastWriteTime = DateTime.MinValue
                });
            }

            return results
                .OrderByDescending(x => x.IsDirectory)
                .ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        public async Task<bool> DirectoryHasAnyItemsAsync(string remotePath)
        {
            EnsureConnected();
            string normPath = NormalizePath(remotePath);
            if (!IsInsideDomainSubtree(normPath))
                throw new UnauthorizedAccessException("Operation restricted to domain subfolders.");

            // Checks both standard files and hidden dotfiles (excluding . and ..)
            string cmd = $"[ -n \"$(ls -A {EscapeShellArg(normPath)} 2>/dev/null)\" ] && echo 'NON_EMPTY' || echo 'EMPTY'";
            var (_, output, _) = await RunCommandAsync(cmd);
            return output.Trim().Equals("NON_EMPTY", StringComparison.Ordinal);
        }

        public async Task ClearDirectoryContentsAsync(string remotePath, Action<string>? onLog = null)
        {
            EnsureConnected();
            string normPath = NormalizePath(remotePath);
            if (!IsInsideDomainSubtree(normPath))
                throw new UnauthorizedAccessException("Clearing files is only permitted inside a domain folder.");

            onLog?.Invoke($"[CLEAN] Clearing existing files in {normPath}...");
            string cmd = $"find {EscapeShellArg(normPath)} -mindepth 1 -maxdepth 1 -exec rm -rf -- {{}} +";
            var (exitCode, _, error) = await RunCommandAsync(cmd);
            if (exitCode != 0)
                throw new InvalidOperationException($"Failed to clear directory: {error}");

            onLog?.Invoke("[CLEAN] Target directory is now empty.");
        }

        public static string BuildAuthenticatedGitUrl(string repoUrl, GitCredentialProfile? cred)
        {
            string trimmed = (repoUrl ?? string.Empty).Trim();
            if (cred == null || string.IsNullOrWhiteSpace(cred.GitUsername) || string.IsNullOrWhiteSpace(cred.AccessToken))
                return trimmed;

            if (Uri.TryCreate(trimmed, UriKind.Absolute, out Uri? uri) &&
                (uri.Scheme.Equals("https", StringComparison.OrdinalIgnoreCase) ||
                 uri.Scheme.Equals("http", StringComparison.OrdinalIgnoreCase)))
            {
                string encodedUser = Uri.EscapeDataString(cred.GitUsername.Trim());
                string encodedToken = Uri.EscapeDataString(cred.AccessToken.Trim());
                var builder = new UriBuilder(uri)
                {
                    UserName = encodedUser,
                    Password = encodedToken
                };
                return builder.Uri.ToString();
            }

            return trimmed;
        }

        public static string StripCredentialsFromGitUrl(string repoUrl)
        {
            string trimmed = (repoUrl ?? string.Empty).Trim();
            if (Uri.TryCreate(trimmed, UriKind.Absolute, out Uri? uri) &&
                (uri.Scheme.Equals("https", StringComparison.OrdinalIgnoreCase) ||
                 uri.Scheme.Equals("http", StringComparison.OrdinalIgnoreCase)))
            {
                var builder = new UriBuilder(uri)
                {
                    UserName = string.Empty,
                    Password = string.Empty
                };
                return builder.Uri.ToString();
            }

            return trimmed;
        }

        public async Task<string> ReadRemoteFileTextAsync(string remoteFilePath)
        {
            EnsureConnected();
            if (!IsInsideDomainSubtree(remoteFilePath))
                throw new UnauthorizedAccessException("Access denied: File operations are only permitted inside a domain folder.");

            return await Task.Run(() =>
            {
                using var ms = new MemoryStream();
                _sftpClient!.DownloadFile(NormalizePath(remoteFilePath), ms);
                return Encoding.UTF8.GetString(ms.ToArray());
            });
        }

        public async Task WriteRemoteFileTextAsync(string remoteFilePath, string content)
        {
            EnsureConnected();
            if (!IsInsideDomainSubtree(remoteFilePath))
                throw new UnauthorizedAccessException("Access denied: File editing is only permitted inside a domain folder.");

            await Task.Run(() =>
            {
                // UTF-8 without BOM so Linux .env, .htaccess, and PHP files parse cleanly
                var utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
                byte[] bytes = utf8NoBom.GetBytes(content);
                using var ms = new MemoryStream(bytes);
                _sftpClient!.UploadFile(ms, NormalizePath(remoteFilePath), canOverride: true);
            });
        }

        public async Task RenameRemoteItemAsync(string currentRemotePath, string newName)
        {
            EnsureConnected();
            string normalizedOld = NormalizePath(currentRemotePath);

            if (!IsInsideDomainSubtree(normalizedOld))
                throw new UnauthorizedAccessException("Renaming is blocked at the 'domains' root level. Open a domain folder first.");

            if (string.IsNullOrWhiteSpace(newName) || newName.Contains('/') || newName.Contains('\\'))
                throw new ArgumentException("Invalid file or folder name.");

            string parentDir = GetParentRemotePath(normalizedOld);
            string normalizedNew = CombineRemotePath(parentDir, newName.Trim());

            await Task.Run(() =>
            {
                if (_sftpClient!.Exists(normalizedNew))
                    throw new IOException($"An item named '{newName}' already exists in this folder.");

                _sftpClient.RenameFile(normalizedOld, normalizedNew);
            });
        }

        public async Task DeleteRemoteItemAsync(RemoteItem item)
        {
            EnsureConnected();
            string target = NormalizePath(item.FullPath);

            if (!IsInsideDomainSubtree(target))
                throw new UnauthorizedAccessException("Deleting is blocked at the 'domains' root level. Open a domain folder first.");

            await Task.Run(() =>
            {
                if (item.IsDirectory)
                {
                    DeleteDirectoryRecursive(_sftpClient!, target);
                }
                else
                {
                    _sftpClient!.DeleteFile(target);
                }
            });
        }

        private static void DeleteDirectoryRecursive(SftpClient sftp, string dirPath)
        {
            foreach (ISftpFile file in sftp.ListDirectory(dirPath))
            {
                if (file.Name == "." || file.Name == "..")
                    continue;

                if (file.IsDirectory)
                {
                    DeleteDirectoryRecursive(sftp, file.FullName);
                }
                else
                {
                    sftp.DeleteFile(file.FullName);
                }
            }
            sftp.DeleteDirectory(dirPath);
        }

        public async Task UploadLocalFileAsync(string localFilePath, string targetDirectory, Action<string>? onLog = null)
        {
            EnsureConnected();
            string normalizedDir = NormalizePath(targetDirectory);

            if (!IsInsideDomainSubtree(normalizedDir))
                throw new UnauthorizedAccessException("Uploading is only allowed inside a specific domain folder.");

            string fileName = Path.GetFileName(localFilePath);
            string remoteDestination = CombineRemotePath(normalizedDir, fileName);

            await Task.Run(() =>
            {
                onLog?.Invoke($"[SFTP] Uploading '{fileName}' to {normalizedDir}...");
                using var fs = File.OpenRead(localFilePath);
                _sftpClient!.UploadFile(fs, remoteDestination, canOverride: true);
                onLog?.Invoke($"[SFTP] Upload complete: {remoteDestination}");
            });
        }

        public async Task CopyRemoteItemAsync(string sourceRemotePath, string destinationDirectory, Action<string>? onLog = null)
        {
            EnsureConnected();
            string normSource = NormalizePath(sourceRemotePath);
            string normDestDir = NormalizePath(destinationDirectory);

            if (!IsInsideDomainSubtree(normSource) || !IsInsideDomainSubtree(normDestDir))
                throw new UnauthorizedAccessException("Copy/Paste is only permitted inside domain folders.");

            string cmd = $"cp -rf {EscapeShellArg(normSource)} {EscapeShellArg(normDestDir)}/";
            onLog?.Invoke($"[COPY] {cmd}");
            var (exitCode, _, error) = await RunCommandAsync(cmd);
            if (exitCode != 0)
                throw new InvalidOperationException($"Server copy failed: {error}");

            onLog?.Invoke("[COPY] Paste completed successfully.");
        }

        public async Task<(int ExitCode, string Output, string Error)> RunCommandAsync(
            string commandText,
            Action<string>? onOutputChunk = null,
            CancellationToken cancellationToken = default)
        {
            EnsureConnected();

            return await Task.Run(() =>
            {
                using SshCommand cmd = _sshClient!.CreateCommand(commandText);
                IAsyncResult asyncResult = cmd.BeginExecute();

                var stdoutBuilder = new StringBuilder();
                var stderrBuilder = new StringBuilder();

                using var outReader = new StreamReader(cmd.OutputStream, Encoding.UTF8);
                using var errReader = new StreamReader(cmd.ExtendedOutputStream, Encoding.UTF8);

                while (!asyncResult.IsCompleted)
                {
                    if (cancellationToken.IsCancellationRequested)
                    {
                        cmd.CancelAsync();
                        throw new OperationCanceledException("SSH command canceled.");
                    }

                    ReadAvailableStream(outReader, stdoutBuilder, onOutputChunk);
                    ReadAvailableStream(errReader, stderrBuilder, onOutputChunk);
                    Thread.Sleep(50);
                }

                cmd.EndExecute(asyncResult);
                ReadAvailableStream(outReader, stdoutBuilder, onOutputChunk);
                ReadAvailableStream(errReader, stderrBuilder, onOutputChunk);

                return (cmd.ExitStatus ?? -1, stdoutBuilder.ToString(), stderrBuilder.ToString());
            }, cancellationToken);
        }

        private static void ReadAvailableStream(StreamReader reader, StringBuilder buffer, Action<string>? callback)
        {
            char[] chunk = new char[1024];
            while (reader.Peek() > -1)
            {
                int read = reader.Read(chunk, 0, chunk.Length);
                if (read > 0)
                {
                    string text = new string(chunk, 0, read);
                    buffer.Append(text);
                    callback?.Invoke(text);
                }
            }
        }

        public static string NormalizePath(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                return "/";

            string normalized = path.Replace('\\', '/').Trim();
            while (normalized.Contains("//"))
                normalized = normalized.Replace("//", "/");

            if (normalized.Length > 1 && normalized.EndsWith('/'))
                normalized = normalized.TrimEnd('/');

            return normalized;
        }

        public static string CombineRemotePath(string basePath, string childName)
        {
            string normBase = NormalizePath(basePath);
            string cleanChild = childName.Trim('/');
            return normBase == "/" ? $"/{cleanChild}" : $"{normBase}/{cleanChild}";
        }

        public static string GetParentRemotePath(string path)
        {
            string norm = NormalizePath(path);
            int lastSlash = norm.LastIndexOf('/');
            if (lastSlash <= 0)
                return "/";
            return norm.Substring(0, lastSlash);
        }

        public static string EscapeShellArg(string value)
        {
            return "'" + value.Replace("'", "'\"'\"'") + "'";
        }

        private void EnsureConnected()
        {
            if (!IsConnected)
                throw new InvalidOperationException("SSH/SFTP session is disconnected.");
        }

        public void Dispose()
        {
            try { _sftpClient?.Disconnect(); _sftpClient?.Dispose(); } catch { }
            try { _sshClient?.Disconnect(); _sshClient?.Dispose(); } catch { }
        }
    }
}