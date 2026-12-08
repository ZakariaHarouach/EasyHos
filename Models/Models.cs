using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace EasyHos.Models
{
    public class HostProfile
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string HostName { get; set; } = string.Empty;
        public string SshUsername { get; set; } = string.Empty;
        public string SshPassword { get; set; } = string.Empty;

        // Matches: ssh -p 65002 u000000000@000.00.000.000 (any flag order or spacing)
        private static readonly Regex PortFlagRegex = new(@"(?:^|\s)-p\s*(\d+)(?:\s|$)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex UserAtHostRegex = new(@"(?<user>[^\s@]+)@(?<host>[^\s:]+)(?::(?<port>\d+))?", RegexOptions.Compiled);

        public int GetPort()
        {
            string rawUser = (SshUsername ?? string.Empty).Trim();
            string rawHost = (HostName ?? string.Empty).Trim();

            // 1. Check "-p 00000" inside SshUsername (e.g., "ssh -p 65002 u000000000@000.00.000.000")
            Match flagMatch = PortFlagRegex.Match(rawUser);
            if (flagMatch.Success && int.TryParse(flagMatch.Groups[1].Value, out int flagPort))
                return flagPort;

            // 2. Check "user@host:port" inside SshUsername
            Match atMatch = UserAtHostRegex.Match(rawUser);
            if (atMatch.Success && atMatch.Groups["port"].Success && int.TryParse(atMatch.Groups["port"].Value, out int atPort))
                return atPort;

            // 3. Fallback: check "host:port" or "user:port"
            string[] userParts = rawUser.Split(':');
            if (userParts.Length == 2 && int.TryParse(userParts[1], out int userColonPort))
                return userColonPort;

            string[] hostParts = rawHost.Split(':');
            if (hostParts.Length == 2 && int.TryParse(hostParts[1], out int hostColonPort))
                return hostColonPort;

            return 22;
        }

        public string GetCleanHost()
        {
            string rawUser = (SshUsername ?? string.Empty).Trim();

            // Extract IP/domain after '@' from "ssh -p 00000 u000000000@000.00.000.000"
            Match atMatch = UserAtHostRegex.Match(rawUser);
            if (atMatch.Success)
                return atMatch.Groups["host"].Value.Trim();

            // Fallback to HostName if SshUsername only contained a bare username
            return (HostName ?? string.Empty).Split(':')[0].Trim();
        }

        public string GetCleanUsername()
        {
            string rawUser = (SshUsername ?? string.Empty).Trim();

            // Extract username before '@' from "ssh -p 00000 u000000000@000.00.000.000"
            Match atMatch = UserAtHostRegex.Match(rawUser);
            if (atMatch.Success)
                return atMatch.Groups["user"].Value.Trim();

            return rawUser.Split(':')[0].Trim();
        }
    }

    public class GitCredentialProfile
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string ProfileName { get; set; } = string.Empty;
        public string GitUsername { get; set; } = string.Empty;
        public string AccessToken { get; set; } = string.Empty;
    }

    public class CommandPreset
    {
        public string Name { get; set; } = string.Empty;
        public List<string> Commands { get; set; } = new List<string>();
    }
}