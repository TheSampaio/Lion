using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace Lion.Mcp.Engine;

/// <summary>The captured outcome of a finished process.</summary>
public sealed record ProcessOutput(int ExitCode, string Output, bool TimedOut, TimeSpan Elapsed);

/// <summary>
/// Starts the engine's executables and nothing else. Every child joins a job object that is closed when
/// this server exits, so no build or player outlives the agent session that started it, even after a crash.
/// Arguments are passed as a list, never through a shell.
/// </summary>
public sealed partial class ChildProcesses : IDisposable
{
	const int MaxCapturedChars = 1 << 20;
	readonly SafeJobHandle _job = CreateKillOnCloseJob();

	/// <param name="automationPipe">The pipe a development player serves; no other child inherits one.</param>
	public Process Start(ProcessStartInfo start, string? automationPipe = null)
	{
		start.UseShellExecute = false;
		start.CreateNoWindow = true;
		start.Environment.Remove("LION_AUTOMATION_PIPE");
		if (automationPipe is not null)
			start.Environment["LION_AUTOMATION_PIPE"] = automationPipe;
		Process process = Process.Start(start) ?? throw new InvalidOperationException($"Could not start {start.FileName}.");
		if (!AssignProcessToJobObject(_job, process.Handle))
			Console.Error.WriteLine($"lion-mcp: could not attach {start.FileName} to the job: {new Win32Exception().Message}");
		return process;
	}

	/// <summary>Runs to completion, killing the whole process tree when the timeout passes.</summary>
	public async Task<ProcessOutput> RunAsync(string executable, IEnumerable<string> arguments, string workingDirectory,
		TimeSpan timeout, CancellationToken cancellation)
	{
		var start = new ProcessStartInfo(executable)
		{
			WorkingDirectory = workingDirectory,
			RedirectStandardOutput = true,
			RedirectStandardError = true,
			StandardOutputEncoding = Encoding.UTF8,
			StandardErrorEncoding = Encoding.UTF8,
		};
		foreach (string argument in arguments)
			start.ArgumentList.Add(argument);

		var clock = Stopwatch.StartNew();
		var output = new StringBuilder();
		var outputClosed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var errorClosed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		void Append(string? line, TaskCompletionSource closed)
		{
			if (line is null)
			{
				closed.TrySetResult();
				return;
			}
			lock (output)
			{
				if (output.Length < MaxCapturedChars)
					output.AppendLine(line);
			}
		}

		using Process process = Start(start);
		var exited = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		process.EnableRaisingEvents = true;
		process.Exited += (_, _) => exited.TrySetResult();
		process.OutputDataReceived += (_, e) => Append(e.Data, outputClosed);
		process.ErrorDataReceived += (_, e) => Append(e.Data, errorClosed);
		process.BeginOutputReadLine();
		process.BeginErrorReadLine();
		if (process.HasExited)
			exited.TrySetResult();

		bool timedOut = false;
		try
		{
			await exited.Task.WaitAsync(timeout, cancellation);
		}
		catch (Exception exception) when (exception is TimeoutException or OperationCanceledException)
		{
			timedOut = exception is TimeoutException;
			process.Kill(entireProcessTree: true);
			await exited.Task.WaitAsync(TimeSpan.FromSeconds(10), CancellationToken.None);
		}

		// The last lines arrive after the exit. A compiler server the build left running can hold the pipes
		// open indefinitely, so waiting for them is bounded.
		try
		{
			await Task.WhenAll(outputClosed.Task, errorClosed.Task).WaitAsync(TimeSpan.FromSeconds(3), CancellationToken.None);
		}
		catch (TimeoutException)
		{
		}

		lock (output)
			return new ProcessOutput(timedOut ? -1 : process.ExitCode, output.ToString(), timedOut, clock.Elapsed);
	}

	public void Dispose() => _job.Dispose();

	static SafeJobHandle CreateKillOnCloseJob()
	{
		SafeJobHandle job = CreateJobObjectW(IntPtr.Zero, null);
		if (job.IsInvalid)
			throw new Win32Exception();

		var limits = new JobObjectExtendedLimitInformation();
		limits.BasicLimitInformation.LimitFlags = JobObjectLimitKillOnJobClose;
		int size = Marshal.SizeOf<JobObjectExtendedLimitInformation>();
		IntPtr buffer = Marshal.AllocHGlobal(size);
		try
		{
			Marshal.StructureToPtr(limits, buffer, false);
			if (!SetInformationJobObject(job, JobObjectExtendedLimitInformationClass, buffer, (uint)size))
				throw new Win32Exception();
		}
		finally
		{
			Marshal.FreeHGlobal(buffer);
		}

		return job;
	}

	const int JobObjectExtendedLimitInformationClass = 9;
	const uint JobObjectLimitKillOnJobClose = 0x2000;

	[StructLayout(LayoutKind.Sequential)]
	struct JobObjectBasicLimitInformation
	{
		public long PerProcessUserTimeLimit;
		public long PerJobUserTimeLimit;
		public uint LimitFlags;
		public UIntPtr MinimumWorkingSetSize;
		public UIntPtr MaximumWorkingSetSize;
		public uint ActiveProcessLimit;
		public UIntPtr Affinity;
		public uint PriorityClass;
		public uint SchedulingClass;
	}

	[StructLayout(LayoutKind.Sequential)]
	struct IoCounters
	{
		public ulong ReadOperationCount, WriteOperationCount, OtherOperationCount;
		public ulong ReadTransferCount, WriteTransferCount, OtherTransferCount;
	}

	[StructLayout(LayoutKind.Sequential)]
	struct JobObjectExtendedLimitInformation
	{
		public JobObjectBasicLimitInformation BasicLimitInformation;
		public IoCounters IoInfo;
		public UIntPtr ProcessMemoryLimit;
		public UIntPtr JobMemoryLimit;
		public UIntPtr PeakProcessMemoryUsed;
		public UIntPtr PeakJobMemoryUsed;
	}

	sealed class SafeJobHandle() : Microsoft.Win32.SafeHandles.SafeHandleZeroOrMinusOneIsInvalid(ownsHandle: true)
	{
		protected override bool ReleaseHandle() => CloseHandle(handle);
	}

	[LibraryImport("kernel32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
	private static partial SafeJobHandle CreateJobObjectW(IntPtr attributes, string? name);

	[LibraryImport("kernel32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static partial bool SetInformationJobObject(SafeJobHandle job, int infoClass, IntPtr info, uint length);

	[LibraryImport("kernel32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static partial bool AssignProcessToJobObject(SafeJobHandle job, IntPtr process);

	[LibraryImport("kernel32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static partial bool CloseHandle(IntPtr handle);
}
