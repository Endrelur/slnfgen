using SlnfGen.Contracts.Install;
using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.ErrorMapping;
using System.Diagnostics;
using System.Text;

namespace SlnfGen.Infrastructure.Install;

/// <summary>
/// Runs a new executable with <c>--version</c>, the same first run that install.sh and install.ps1 make. The program is
/// started without a shell and gets no input. Its output is read up to a limit, and a program that runs past the time limit
/// or prints too much is stopped with the processes it started.
/// </summary>
internal sealed class ProgramVersionProbe(ProbeLimits limits) : IBinaryProbe
{
    private const string VersionArgument = "--version";
    private const string ProgramDescription = "Program";
    private const int ReadChunkBytes = 4096;

    /// <summary>
    /// Runs the executable with <c>--version</c> and returns its trimmed output.
    /// </summary>
    /// <param name="executablePath">The executable to run.</param>
    /// <returns>The trimmed output, or a failure that names the path and the reason.</returns>
    public Result<string> ReadVersionOutput(string executablePath)
    {
        var failure = new BoundaryFailure(ErrorCode.UpdateArchiveInvalid, executablePath, ProgramDescription);
        return BoundaryGuard.Run(failure, () => RunProgramAsync(failure).GetAwaiter().GetResult()).Bind(inner => inner);
    }

    private async Task<Result<string>> RunProgramAsync(BoundaryFailure failure)
    {
        using Process process = StartProgram(failure.Path);
        using var deadline = new CancellationTokenSource(limits.Timeout);
        try
        {
            ProgramOutput output = await CollectOutputAsync(process, deadline.Token).ConfigureAwait(false);
            if (output.TooLarge)
            {
                return failure.Fail<string>($"printed more than {limits.MaxOutputBytes} bytes.");
            }

            if (process.ExitCode != 0)
            {
                return failure.Fail<string>($"exited with code {process.ExitCode}.");
            }

            return Result.Success(Encoding.UTF8.GetString(output.Bytes).Trim());
        }
        finally
        {
            // A program that is still running here passed the time limit, or printed too much. It and its children are stopped,
            // and the time limit ends as a cancellation that the boundary reports.
            StopIfRunning(process);
        }
    }

    private static Process StartProgram(string executablePath)
    {
        var start = new ProcessStartInfo(executablePath)
        {
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            WorkingDirectory = Path.GetDirectoryName(executablePath) ?? string.Empty,
        };
        start.ArgumentList.Add(VersionArgument);
        Process process = Process.Start(start) ?? throw new IOException("the process did not start");

        // Closing the input at once means that a program which reads input sees its end, and does not wait for it.
        process.StandardInput.Close();
        return process;
    }

    private async Task<ProgramOutput> CollectOutputAsync(Process process, CancellationToken cancellationToken)
    {
        Task<ProgramOutput> output = ReadOutputAsync(process, cancellationToken);
        Task drained = process.StandardError.BaseStream.CopyToAsync(Stream.Null, cancellationToken);
        await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
        ProgramOutput result = await output.ConfigureAwait(false);
        await drained.ConfigureAwait(false);
        return result;
    }

    private async Task<ProgramOutput> ReadOutputAsync(Process process, CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        byte[] chunk = new byte[ReadChunkBytes];
        Stream stdout = process.StandardOutput.BaseStream;
        while (true)
        {
            int read = await stdout.ReadAsync(chunk.AsMemory(), cancellationToken).ConfigureAwait(false);
            if (read == 0)
            {
                return new ProgramOutput(buffer.ToArray(), TooLarge: false);
            }

            await buffer.WriteAsync(chunk.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
            if (buffer.Length > limits.MaxOutputBytes)
            {
                StopIfRunning(process);
                return new ProgramOutput(Array.Empty<byte>(), TooLarge: true);
            }
        }
    }

    private static void StopIfRunning(Process process)
    {
        if (!process.HasExited)
        {
            process.Kill(entireProcessTree: true);
        }
    }

    /// <summary>
    /// The output of one run: the bytes that were read, and whether the program printed more than the limit.
    /// </summary>
    /// <param name="Bytes">The bytes read, which are empty when the output was too large.</param>
    /// <param name="TooLarge">True when the program printed more than the limit.</param>
    private sealed record ProgramOutput(byte[] Bytes, bool TooLarge);
}
