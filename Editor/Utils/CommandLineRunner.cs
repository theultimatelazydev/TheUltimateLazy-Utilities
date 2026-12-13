using System;
using System.Diagnostics;
using System.Text;

namespace UltimateLazy.Tools.Editor
{
    /// <summary>
    /// Runs a command line tool and captures what it prints. Safe to call from a background
    /// thread: it touches no Unity API.
    /// </summary>
    public static class CommandLineRunner
    {
        public struct Result
        {
            /// <summary>False when the executable could not be started (usually: not installed).</summary>
            public bool Started;

            /// <summary>True when the process was killed for running past the timeout.</summary>
            public bool TimedOut;

            public int ExitCode;

            /// <summary>Standard output, trimmed.</summary>
            public string Output;

            /// <summary>Standard error, trimmed, or the exception message when it did not start.</summary>
            public string Error;

            public bool Succeeded => Started && !TimedOut && ExitCode == 0;
        }

        /// <param name="timeoutMs">Kill the process after this long; negative waits forever.</param>
        public static Result Run(string fileName, string arguments, int timeoutMs = -1)
        {
            var result = new Result { Output = string.Empty, Error = string.Empty };
            var output = new StringBuilder();
            var error = new StringBuilder();

            try
            {
                using (var process = new Process())
                {
                    process.StartInfo.FileName = fileName;
                    process.StartInfo.Arguments = arguments;
                    process.StartInfo.RedirectStandardOutput = true;
                    process.StartInfo.RedirectStandardError = true;
                    process.StartInfo.StandardOutputEncoding = Encoding.UTF8;
                    process.StartInfo.StandardErrorEncoding = Encoding.UTF8;
                    process.StartInfo.UseShellExecute = false;
                    process.StartInfo.CreateNoWindow = true;

                    // Both streams are read as they arrive, so a chatty process can't fill a
                    // pipe and hang, and the timeout below still works.
                    process.OutputDataReceived += (sender, e) =>
                    {
                        if (e.Data != null)
                        {
                            lock (output)
                                output.AppendLine(e.Data);
                        }
                    };
                    process.ErrorDataReceived += (sender, e) =>
                    {
                        if (e.Data != null)
                        {
                            lock (error)
                                error.AppendLine(e.Data);
                        }
                    };

                    process.Start();
                    result.Started = true;
                    process.BeginOutputReadLine();
                    process.BeginErrorReadLine();

                    if (timeoutMs >= 0 && !process.WaitForExit(timeoutMs))
                    {
                        result.TimedOut = true;
                        try
                        {
                            process.Kill();
                        }
                        catch (Exception)
                        {
                            // Already gone.
                        }
                    }
                    else
                    {
                        // The overload without a timeout also waits for the readers to finish.
                        process.WaitForExit();
                        result.ExitCode = process.ExitCode;
                    }
                }
            }
            catch (Exception ex)
            {
                result.Error = ex.Message;
                return result;
            }

            lock (output)
                result.Output = output.ToString().Trim();
            lock (error)
                result.Error = error.ToString().Trim();

            return result;
        }
    }
}
