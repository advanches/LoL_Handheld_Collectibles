namespace LoL.RemoteInventoryAssets.Editor
{
    using System;
    using System.Diagnostics;
    using System.IO;
    using System.Net;
    using System.Net.Sockets;
    using System.Text;
    using UnityEditor;
    using UnityEngine;
    using Debug = UnityEngine.Debug;

    /// <summary>
    /// Serves local files over HTTPS+CORS and opens the production Awakening WebGL
    /// deep link with <c>remote_asset_url</c> (GLB only) or
    /// <c>remote_asset_package_url</c> (full export folder).
    /// </summary>
    public static class RemoteInventoryHarnessTestLauncher
    {
        private const string PidPrefsKey = "LoL.RemoteInventory.LocalHttpsServerPid";
        private const string PortPrefsKey = "LoL.RemoteInventory.LocalHttpsServerPort";
        private const string DirPrefsKey = "LoL.RemoteInventory.LocalHttpsServerDir";

        public static bool TryLaunch(string glbPath, out string errorMessage)
        {
            errorMessage = null;

            if (string.IsNullOrEmpty(glbPath) || !File.Exists(glbPath))
            {
                errorMessage = "GLB file not found. Export an asset or select a GLB first.";
                return false;
            }

            try
            {
                var serveDirectory = Path.GetDirectoryName(glbPath);
                if (string.IsNullOrEmpty(serveDirectory) || !Directory.Exists(serveDirectory))
                {
                    errorMessage = "Could not resolve the GLB parent directory to serve.";
                    return false;
                }

                var fileName = Path.GetFileName(glbPath);
                return TryServeAndOpenDeepLink(
                    serveDirectory,
                    queryParamName: "remote_asset_url",
                    queryParamValueFactory: port =>
                        $"https://{RemoteInventoryAssetExportConstants.LocalHttpsServerBind}:{port}/" +
                        Uri.EscapeDataString(fileName),
                    successSummaryFactory: (servedUrl, deepLink) =>
                        "Started a local HTTPS server and opened the production Awakening WebGL client.\n\n" +
                        $"GLB URL:\n{servedUrl}\n\n" +
                        $"Deep link:\n{deepLink}\n\n" +
                        "If the GLB fails to load, open the GLB URL once in your browser, " +
                        "accept the self-signed certificate warning, then reload Awakening.",
                    out errorMessage);
            }
            catch (Exception ex)
            {
                errorMessage = $"Failed to launch production WebGL test:\n{ex.Message}";
                Debug.LogException(ex);
                return false;
            }
        }

        /// <summary>
        /// Serves an export package directory (metadata.json, icon.png, model.glb)
        /// and opens production with <c>remote_asset_package_url</c> so the harness
        /// shows pedestal + hand equip + metadata UI.
        /// </summary>
        public static bool TryLaunchPackage(string packageDirectory, out string errorMessage)
        {
            errorMessage = null;

            if (string.IsNullOrEmpty(packageDirectory) || !Directory.Exists(packageDirectory))
            {
                errorMessage =
                    "Export package folder not found. Export an asset or select a package folder first.";
                return false;
            }

            if (!TryValidatePackageDirectory(packageDirectory, out errorMessage))
                return false;

            try
            {
                packageDirectory = Path.GetFullPath(packageDirectory);

                return TryServeAndOpenDeepLink(
                    packageDirectory,
                    queryParamName: "remote_asset_package_url",
                    queryParamValueFactory: port =>
                        $"https://{RemoteInventoryAssetExportConstants.LocalHttpsServerBind}:{port}/",
                    successSummaryFactory: (servedUrl, deepLink) =>
                        "Started a local HTTPS server and opened the production Awakening WebGL client.\n\n" +
                        $"Package URL:\n{servedUrl}\n\n" +
                        $"Deep link:\n{deepLink}\n\n" +
                        "This loads metadata.json, icon.png, and model.glb like a remote_asset_id.\n\n" +
                        "If assets fail to load, open the package URL once in your browser, " +
                        "accept the self-signed certificate warning, then reload Awakening.",
                    out errorMessage);
            }
            catch (Exception ex)
            {
                errorMessage = $"Failed to launch package production WebGL test:\n{ex.Message}";
                Debug.LogException(ex);
                return false;
            }
        }

        /// <summary>
        /// Stops the local HTTPS server started by this launcher, if one is tracked.
        /// </summary>
        public static void StopLocalHttpsServer()
        {
            StopTrackedServer();
        }

        public static bool TryValidatePackageDirectory(string packageDirectory, out string errorMessage)
        {
            errorMessage = null;

            if (string.IsNullOrEmpty(packageDirectory) || !Directory.Exists(packageDirectory))
            {
                errorMessage = "Package directory does not exist.";
                return false;
            }

            var required = new[]
            {
                RemoteInventoryAssetExportConstants.MetadataFileName,
                RemoteInventoryAssetExportConstants.IconFileName,
                RemoteInventoryAssetExportConstants.GlbFileName,
            };

            foreach (var fileName in required)
            {
                var path = Path.Combine(packageDirectory, fileName);
                if (!File.Exists(path))
                {
                    errorMessage =
                        $"Package folder is missing '{fileName}'.\n" +
                        "Select the export folder that contains metadata.json, icon.png, and model.glb.";
                    return false;
                }
            }

            return true;
        }

        private static bool TryServeAndOpenDeepLink(
            string serveDirectory,
            string queryParamName,
            Func<int, string> queryParamValueFactory,
            Func<string, string, string> successSummaryFactory,
            out string errorMessage)
        {
            errorMessage = null;

            if (!TryEnsureTlsFiles(out var certPath, out var keyPath, out var tlsError))
            {
                errorMessage = tlsError;
                return false;
            }

            if (!TryEnsurePython(out var pythonPath, out var pythonError))
            {
                errorMessage = pythonError;
                return false;
            }

            var scriptPath = ToAbsoluteProjectPath(
                RemoteInventoryAssetExportConstants.LocalHttpsServerScriptPath);
            if (!File.Exists(scriptPath))
            {
                errorMessage =
                    "Local HTTPS server script not found at:\n" +
                    RemoteInventoryAssetExportConstants.LocalHttpsServerScriptPath;
                return false;
            }

            var port = RemoteInventoryAssetExportConstants.LocalHttpsServerPort;
            if (!TryStartOrReuseServer(
                    pythonPath,
                    scriptPath,
                    serveDirectory,
                    certPath,
                    keyPath,
                    port,
                    out var serverError))
            {
                errorMessage = serverError;
                return false;
            }

            var servedUrl = queryParamValueFactory(port);
            var deepLink =
                $"{RemoteInventoryAssetExportConstants.ProductionAwakeningClientUrl}/play" +
                $"?{queryParamName}={Uri.EscapeDataString(servedUrl)}";

            Application.OpenURL(deepLink);

            EditorUtility.DisplayDialog(
                RemoteInventoryAssetExportConstants.WindowTitle,
                successSummaryFactory(servedUrl, deepLink),
                "OK");

            Debug.Log(
                "[RemoteInventoryHarness] Production WebGL test launched.\n" +
                $"server={servedUrl}\ndeepLink={deepLink}");
            return true;
        }

        private static bool TryEnsurePython(out string pythonPath, out string errorMessage)
        {
            pythonPath = null;
            errorMessage = null;

            var candidates = new[]
            {
                "/usr/local/bin/python3",
                "/opt/homebrew/bin/python3",
                "/usr/bin/python3",
                "python3",
                "python",
            };

            foreach (var candidate in candidates)
            {
                if (candidate.Contains('/') && !File.Exists(candidate))
                    continue;

                try
                {
                    var probe = StartProcess(candidate, "--version", workingDirectory: null, waitForExit: true);
                    if (probe != null && probe.ExitCode == 0)
                    {
                        pythonPath = candidate;
                        return true;
                    }
                }
                catch
                {
                    // try next candidate
                }
            }

            errorMessage =
                "Python 3 was not found. Install Python 3 and ensure `python3` is on PATH.";
            return false;
        }

        private static bool TryEnsureTlsFiles(out string certPath, out string keyPath, out string errorMessage)
        {
            errorMessage = null;
            var tlsDir = Path.Combine(
                Application.temporaryCachePath,
                "RemoteInventoryLocalHttps");
            Directory.CreateDirectory(tlsDir);

            certPath = Path.Combine(tlsDir, "cert.pem");
            keyPath = Path.Combine(tlsDir, "key.pem");

            if (File.Exists(certPath) && File.Exists(keyPath))
                return true;

            var openssl = FindOpenSsl();
            if (string.IsNullOrEmpty(openssl))
            {
                errorMessage =
                    "OpenSSL was not found. Install OpenSSL (or Xcode CLT) to generate a " +
                    "local self-signed certificate for HTTPS WebGL testing.";
                return false;
            }

            var args =
                "req -x509 -newkey rsa:2048 " +
                $"-keyout \"{keyPath}\" -out \"{certPath}\" " +
                "-days 825 -nodes " +
                "-subj \"/CN=127.0.0.1\" " +
                "-addext \"subjectAltName=IP:127.0.0.1,DNS:localhost\"";

            var process = StartProcess(openssl, args, workingDirectory: tlsDir, waitForExit: true);
            if (process == null || process.ExitCode != 0 || !File.Exists(certPath) || !File.Exists(keyPath))
            {
                // Older openssl may not support -addext; retry without it.
                args =
                    "req -x509 -newkey rsa:2048 " +
                    $"-keyout \"{keyPath}\" -out \"{certPath}\" " +
                    "-days 825 -nodes " +
                    "-subj \"/CN=127.0.0.1\"";
                process = StartProcess(openssl, args, workingDirectory: tlsDir, waitForExit: true);
            }

            if (process == null || process.ExitCode != 0 || !File.Exists(certPath) || !File.Exists(keyPath))
            {
                errorMessage = "Failed to generate a local TLS certificate with OpenSSL.";
                return false;
            }

            return true;
        }

        private static string FindOpenSsl()
        {
            var candidates = new[]
            {
                "/usr/local/bin/openssl",
                "/opt/homebrew/bin/openssl",
                "/usr/bin/openssl",
                "openssl",
            };

            foreach (var candidate in candidates)
            {
                if (candidate.Contains('/') && !File.Exists(candidate))
                    continue;
                return candidate;
            }

            return null;
        }

        private static bool TryStartOrReuseServer(
            string pythonPath,
            string scriptPath,
            string serveDirectory,
            string certPath,
            string keyPath,
            int port,
            out string errorMessage)
        {
            errorMessage = null;
            serveDirectory = Path.GetFullPath(serveDirectory);

            if (TryReuseExistingServer(serveDirectory, port))
                return true;

            // Different directory (or stale tracking) — stop what we can, then start fresh.
            StopTrackedServer();
            TryStopListenerOnPort(port);

            var portFreeDeadline = DateTime.UtcNow.AddSeconds(2);
            while (IsPortOpen(port) && DateTime.UtcNow < portFreeDeadline)
                System.Threading.Thread.Sleep(100);

            // If something is still listening but already serves this directory, adopt it.
            if (IsPortOpen(port))
            {
                if (TryReuseExistingServer(serveDirectory, port))
                    return true;

                errorMessage =
                    $"Port {port} is already in use by another process that is not serving:\n" +
                    $"{serveDirectory}\n\n" +
                    "Stop that process or change LocalHttpsServerPort.";
                return false;
            }

            var args = new StringBuilder();
            args.Append('"').Append(scriptPath).Append('"');
            args.Append(" --directory \"").Append(serveDirectory).Append('"');
            args.Append(" --port ").Append(port);
            args.Append(" --bind ").Append(RemoteInventoryAssetExportConstants.LocalHttpsServerBind);
            args.Append(" --cert \"").Append(certPath).Append('"');
            args.Append(" --key \"").Append(keyPath).Append('"');

            var process = StartProcess(
                pythonPath,
                args.ToString(),
                workingDirectory: serveDirectory,
                waitForExit: false);

            if (process == null || process.HasExited)
            {
                errorMessage = "Failed to start the local HTTPS Python server.";
                return false;
            }

            // Brief wait for bind.
            var deadline = DateTime.UtcNow.AddSeconds(3);
            while (DateTime.UtcNow < deadline)
            {
                if (process.HasExited)
                {
                    errorMessage = "Local HTTPS server exited immediately after start.";
                    return false;
                }

                if (IsPortOpen(port))
                    break;

                System.Threading.Thread.Sleep(100);
            }

            if (!IsPortOpen(port))
            {
                try
                {
                    if (!process.HasExited)
                        process.Kill();
                }
                catch
                {
                    // ignored
                }

                errorMessage = $"Local HTTPS server did not open port {port}.";
                return false;
            }

            RememberServer(process.Id, port, serveDirectory);
            Debug.Log(
                "[RemoteInventoryHarness] Local HTTPS server started.\n" +
                $"pid={process.Id} " +
                $"url=https://{RemoteInventoryAssetExportConstants.LocalHttpsServerBind}:{port}/ " +
                $"directory={serveDirectory}");
            return true;
        }

        private static bool TryReuseExistingServer(string serveDirectory, int port)
        {
            if (!IsPortOpen(port))
                return false;

            var existingPid = EditorPrefs.GetInt(PidPrefsKey, 0);
            var existingPort = EditorPrefs.GetInt(PortPrefsKey, 0);
            var existingDir = EditorPrefs.GetString(DirPrefsKey, string.Empty);

            if (existingPort == port
                && string.Equals(existingDir, serveDirectory, StringComparison.OrdinalIgnoreCase)
                && (existingPid <= 0 || IsProcessRunning(existingPid) || IsPortOpen(port)))
            {
                if (existingPid > 0 && IsProcessRunning(existingPid))
                {
                    RememberServer(existingPid, port, serveDirectory);
                    return true;
                }

                if (TryFindListenerPid(port, out var listenerPid))
                {
                    RememberServer(listenerPid, port, serveDirectory);
                    return true;
                }

                // Port is open and prefs say this directory — reuse even without a PID.
                RememberServer(existingPid > 0 ? existingPid : 0, port, serveDirectory);
                return true;
            }

            if (TryFindListenerPid(port, out var pid)
                && TryGetServeDirectoryFromProcess(pid, out var listenerDir)
                && string.Equals(listenerDir, serveDirectory, StringComparison.OrdinalIgnoreCase))
            {
                RememberServer(pid, port, serveDirectory);
                return true;
            }

            return false;
        }

        private static void RememberServer(int pid, int port, string serveDirectory)
        {
            if (pid > 0)
                EditorPrefs.SetInt(PidPrefsKey, pid);
            else
                EditorPrefs.DeleteKey(PidPrefsKey);

            EditorPrefs.SetInt(PortPrefsKey, port);
            EditorPrefs.SetString(DirPrefsKey, serveDirectory);
        }

        private static void TryStopListenerOnPort(int port)
        {
            if (!TryFindListenerPid(port, out var pid) || pid <= 0)
                return;

            try
            {
                if (IsProcessRunning(pid))
                    Process.GetProcessById(pid).Kill();
            }
            catch
            {
                // ignored
            }
        }

        private static bool TryFindListenerPid(int port, out int pid)
        {
            pid = 0;

            try
            {
                // Prefer LISTEN sockets on this port (macOS/Linux).
                var process = StartProcess(
                    "lsof",
                    $"-nP -iTCP:{port} -sTCP:LISTEN -t",
                    workingDirectory: null,
                    waitForExit: true);

                if (process == null || process.ExitCode != 0)
                    return false;

                var output = process.StandardOutput.ReadToEnd();
                if (string.IsNullOrWhiteSpace(output))
                    return false;

                foreach (var line in output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    if (int.TryParse(line.Trim(), out pid) && pid > 0)
                        return true;
                }
            }
            catch
            {
                // ignored
            }

            pid = 0;
            return false;
        }

        private static bool TryGetServeDirectoryFromProcess(int pid, out string serveDirectory)
        {
            serveDirectory = null;
            if (pid <= 0)
                return false;

            try
            {
                var process = StartProcess(
                    "ps",
                    $"-p {pid} -o args=",
                    workingDirectory: null,
                    waitForExit: true);

                if (process == null)
                    return false;

                var args = process.StandardOutput.ReadToEnd();
                if (string.IsNullOrWhiteSpace(args))
                    return false;

                // local_glb_https_server.py --directory "/path/to/dir" ...
                const string marker = "--directory ";
                var markerIndex = args.IndexOf(marker, StringComparison.Ordinal);
                if (markerIndex < 0)
                    return false;

                var valueStart = markerIndex + marker.Length;
                if (valueStart >= args.Length)
                    return false;

                string raw;
                if (args[valueStart] == '"')
                {
                    var end = args.IndexOf('"', valueStart + 1);
                    if (end < 0)
                        return false;
                    raw = args.Substring(valueStart + 1, end - valueStart - 1);
                }
                else
                {
                    var end = valueStart;
                    while (end < args.Length && !char.IsWhiteSpace(args[end]))
                        end++;
                    raw = args.Substring(valueStart, end - valueStart);
                }

                if (string.IsNullOrWhiteSpace(raw) || !Directory.Exists(raw))
                    return false;

                serveDirectory = Path.GetFullPath(raw);
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static void StopTrackedServer()
        {
            var pid = EditorPrefs.GetInt(PidPrefsKey, 0);
            var port = EditorPrefs.GetInt(PortPrefsKey, 0);
            var directory = EditorPrefs.GetString(DirPrefsKey, string.Empty);
            var wasRunning = pid > 0 && IsProcessRunning(pid);

            if (wasRunning)
            {
                try
                {
                    Process.GetProcessById(pid).Kill();
                }
                catch
                {
                    // ignored
                }
            }

            if (wasRunning || port > 0 || !string.IsNullOrEmpty(directory))
            {
                Debug.Log(
                    "[RemoteInventoryHarness] Local HTTPS server stopped.\n" +
                    $"pid={pid} port={port} directory={directory}");
            }

            EditorPrefs.DeleteKey(PidPrefsKey);
            EditorPrefs.DeleteKey(PortPrefsKey);
            EditorPrefs.DeleteKey(DirPrefsKey);
        }

        private static bool IsProcessRunning(int pid)
        {
            try
            {
                var process = Process.GetProcessById(pid);
                return process != null && !process.HasExited;
            }
            catch
            {
                return false;
            }
        }

        private static bool IsPortOpen(int port)
        {
            try
            {
                using (var client = new TcpClient())
                {
                    var result = client.BeginConnect(
                        IPAddress.Loopback,
                        port,
                        null,
                        null);
                    var success = result.AsyncWaitHandle.WaitOne(TimeSpan.FromMilliseconds(150));
                    if (!success)
                        return false;

                    client.EndConnect(result);
                    return true;
                }
            }
            catch
            {
                return false;
            }
        }

        private static Process StartProcess(
            string fileName,
            string arguments,
            string workingDirectory,
            bool waitForExit)
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = arguments,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };

            if (!string.IsNullOrEmpty(workingDirectory))
                startInfo.WorkingDirectory = workingDirectory;

            var process = Process.Start(startInfo);
            if (process == null)
                return null;

            if (waitForExit)
                process.WaitForExit(15000);

            return process;
        }

        private static string ToAbsoluteProjectPath(string assetPath)
        {
            var projectRoot = Path.GetDirectoryName(Application.dataPath);
            return Path.GetFullPath(Path.Combine(projectRoot ?? string.Empty, assetPath));
        }
    }
}
