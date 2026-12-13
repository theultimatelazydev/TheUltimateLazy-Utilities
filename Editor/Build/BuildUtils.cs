using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.Build.Reporting;
using Logger = UnityEngine.Debug;

namespace UltimateLazy.Tools.Editor
{
    /// <summary>
    /// The parts every build script ends up writing again: reading command line arguments,
    /// leaving the Editor with the right exit code, zipping the result and writing its checksum.
    /// </summary>
    public static class BuildUtils
    {
        /// <summary>
        /// Value of a command line argument given as "-name value" or "-name=value". Returns
        /// <paramref name="defaultValue"/> when the argument is missing or has no value.
        /// </summary>
        public static string GetCommandLineArgument(string name, string defaultValue = null)
        {
            return GetArgument(Environment.GetCommandLineArgs(), name, defaultValue);
        }

        /// <summary>True when "-name" is on the command line, with or without a value.</summary>
        public static bool HasCommandLineArgument(string name)
        {
            return HasArgument(Environment.GetCommandLineArgs(), name);
        }

        /// <summary>Same as <see cref="GetCommandLineArgument"/>, for a list of arguments you already have.</summary>
        public static string GetArgument(
            string[] arguments,
            string name,
            string defaultValue = null
        )
        {
            var flag = ToFlag(name);

            for (var i = 0; i < arguments.Length; i++)
            {
                var argument = arguments[i];

                if (argument.StartsWith(flag + "=", StringComparison.Ordinal))
                {
                    var value = argument.Substring(flag.Length + 1);
                    return value.Length > 0 ? value : defaultValue;
                }

                if (argument != flag)
                {
                    continue;
                }

                var hasValue =
                    i + 1 < arguments.Length
                    && !arguments[i + 1].StartsWith("-", StringComparison.Ordinal);
                return hasValue ? arguments[i + 1] : defaultValue;
            }

            return defaultValue;
        }

        /// <summary>Same as <see cref="HasCommandLineArgument"/>, for a list of arguments you already have.</summary>
        public static bool HasArgument(string[] arguments, string name)
        {
            var flag = ToFlag(name);
            return arguments.Any(argument =>
                argument == flag || argument.StartsWith(flag + "=", StringComparison.Ordinal)
            );
        }

        /// <summary>Paths of the scenes that are enabled in the build settings, in order.</summary>
        public static string[] GetEnabledScenes()
        {
            return EditorBuildSettings
                .scenes.Where(scene => scene.enabled && !string.IsNullOrEmpty(scene.path))
                .Select(scene => scene.path)
                .ToArray();
        }

        /// <summary>True when the build finished without errors.</summary>
        public static bool Succeeded(BuildReport report)
        {
            return report != null && report.summary.result == BuildResult.Succeeded;
        }

        /// <summary>
        /// Runs a build started with -executeMethod and closes the Editor with exit code 0 when
        /// <paramref name="build"/> returns true, or 1 when it returns false or throws. The
        /// script that launched Unity can then tell whether the build worked.
        /// </summary>
        public static void RunAndExit(Func<bool> build)
        {
            var exitCode = 1;

            try
            {
                exitCode = build() ? 0 : 1;
            }
            catch (Exception exception)
            {
                Logger.LogException(exception);
            }

            EditorApplication.Exit(exitCode);
        }

        /// <summary>
        /// Zips everything inside <paramref name="folder"/> into <paramref name="zipPath"/>,
        /// replacing a zip that is already there. Entries are relative to the folder, so the
        /// zip unpacks to its contents. <paramref name="shouldInclude"/> gets each entry's path
        /// inside the zip (with forward slashes) and can leave it out.
        /// </summary>
        /// <returns>How many files went into the zip.</returns>
        public static int ZipFolder(
            string folder,
            string zipPath,
            Func<string, bool> shouldInclude = null
        )
        {
            if (!Directory.Exists(folder))
            {
                throw new DirectoryNotFoundException(
                    $"Nothing to zip, there is no folder at {folder}"
                );
            }

            var fullFolder = Path.GetFullPath(folder);
            var fullZip = Path.GetFullPath(zipPath);

            var zipFolder = Path.GetDirectoryName(fullZip);
            if (!string.IsNullOrEmpty(zipFolder))
            {
                Directory.CreateDirectory(zipFolder);
            }

            if (File.Exists(fullZip))
            {
                File.Delete(fullZip);
            }

            var count = 0;

            using (var archive = ZipFile.Open(fullZip, ZipArchiveMode.Create))
            {
                foreach (
                    var file in Directory.GetFiles(fullFolder, "*", SearchOption.AllDirectories)
                )
                {
                    // The zip itself, when it is written inside the folder it packs.
                    if (
                        string.Equals(
                            Path.GetFullPath(file),
                            fullZip,
                            StringComparison.OrdinalIgnoreCase
                        )
                    )
                    {
                        continue;
                    }

                    var entry = file.Substring(fullFolder.Length)
                        .TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                        .Replace('\\', '/');

                    if (shouldInclude != null && !shouldInclude(entry))
                    {
                        continue;
                    }

                    archive.CreateEntryFromFile(file, entry, CompressionLevel.Optimal);
                    count++;
                }
            }

            return count;
        }

        /// <summary>SHA-256 of a file, as lowercase hexadecimal.</summary>
        public static string GetSha256(string filePath)
        {
            using (var stream = File.OpenRead(filePath))
            using (var sha = SHA256.Create())
            {
                return BitConverter
                    .ToString(sha.ComputeHash(stream))
                    .Replace("-", string.Empty)
                    .ToLowerInvariant();
            }
        }

        /// <summary>
        /// Writes the file's SHA-256 next to it as "name.ext.sha256", in the format the shasum
        /// and sha256sum tools check, so whoever downloads the file can tell it arrived intact.
        /// </summary>
        /// <returns>The hash.</returns>
        public static string WriteChecksum(string filePath)
        {
            var hash = GetSha256(filePath);
            File.WriteAllText(filePath + ".sha256", $"{hash}  {Path.GetFileName(filePath)}\n");
            return hash;
        }

        private static string ToFlag(string name)
        {
            return name.StartsWith("-", StringComparison.Ordinal) ? name : "-" + name;
        }
    }
}
