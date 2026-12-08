using System.IO;
using System.IO.Pipes;
using CctvTray.Core.Settings;
using Microsoft.Extensions.Logging;

namespace CctvTray.App.Platform;

/// <summary>
/// Sorgt dafür, dass nur eine Instanz je Windows-Sitzung läuft: Die erste hält den Mutex
/// <c>Local\CCTVTray-{GUID}</c> und lauscht auf einer Named Pipe; jede weitere schickt <c>show</c> und beendet sich.
/// Ist <c>CCTVTRAY_HOME</c> gesetzt, gelten Mutex und Pipe nur für diesen Ordner (<see cref="InstanceScope"/>).
/// </summary>
public sealed class SingleInstance : IDisposable
{
    /// <summary>Nachricht, mit der eine zweite Instanz das Flyout der ersten öffnet.</summary>
    public const string ShowMessage = "show";

    private const string Id = "7C3F2A8E-5B1D-4E6A-9F0C-2D8B4A6E1C93";
    private static readonly string Scope = InstanceScope.Suffix(Environment.GetEnvironmentVariable(SettingsStore.HomeVariable));
    private static readonly string MutexName = $@"Local\CCTVTray-{{{Id}}}{Scope}";
    private static readonly string PipeName = $"CCTVTray-{Id}-{Environment.UserName}-{System.Diagnostics.Process.GetCurrentProcess().SessionId}{Scope}";

    private readonly Mutex _mutex;
    private readonly CancellationTokenSource _stop = new();
    private ILogger? _logger;

    private SingleInstance(Mutex mutex) => _mutex = mutex;

    /// <summary>Eine weitere Instanz hat <c>show</c> geschickt (auf einem Threadpool-Thread).</summary>
    public event EventHandler? ShowRequested;

    /// <summary>Eine weitere Instanz hat ein weitergeleitetes Debug-Argument geschickt (<see cref="DevMode.ForwardedArguments"/>).</summary>
    public event EventHandler<string>? DevMessageReceived;

    /// <summary>
    /// Versucht, die erste Instanz zu werden.
    /// </summary>
    /// <returns>Die Instanz-Sperre oder <c>null</c>, wenn bereits eine Instanz läuft.</returns>
    public static SingleInstance? TryAcquire()
    {
        var mutex = new Mutex(true, MutexName, out var createdNew);
        if (createdNew)
        {
            return new SingleInstance(mutex);
        }

        mutex.Dispose();
        return null;
    }

    /// <summary>
    /// Schickt der laufenden Instanz <c>show</c>.
    /// </summary>
    /// <returns><see langword="true"/>, wenn die Nachricht zugestellt wurde.</returns>
    public static bool SignalShow() => Signal(ShowMessage);

    /// <summary>
    /// Schickt der laufenden Instanz eine Nachricht.
    /// </summary>
    /// <param name="message"><see cref="ShowMessage"/> oder ein Argument aus <see cref="DevMode.ForwardedArguments"/>.</param>
    /// <returns><see langword="true"/>, wenn die Nachricht zugestellt wurde.</returns>
    public static bool Signal(string message)
    {
        try
        {
            using var client = new NamedPipeClientStream(".", PipeName, PipeDirection.Out);
            client.Connect(3000);
            using var writer = new StreamWriter(client);
            writer.WriteLine(message);
            return true;
        }
        catch (Exception ex) when (ex is TimeoutException or IOException)
        {
            return false;
        }
    }

    /// <summary>
    /// Startet das Lauschen auf weitere Instanzen.
    /// </summary>
    /// <param name="logger">Logger.</param>
    public void Listen(ILogger logger)
    {
        _logger = logger;
        _ = ListenAsync(_stop.Token);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _stop.Cancel();
        _mutex.ReleaseMutex();
        _mutex.Dispose();
    }

    private async Task ListenAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            try
            {
                await using var server = new NamedPipeServerStream(
                    PipeName, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await server.WaitForConnectionAsync(token);
                using var reader = new StreamReader(server);
                var line = await reader.ReadLineAsync(token);
                _logger?.LogInformation("Einzelinstanz: {Message} received", line);
                if (line == ShowMessage)
                {
                    ShowRequested?.Invoke(this, EventArgs.Empty);
                }
                else if (line is not null && DevMode.IsEnabled && DevMode.ForwardedArguments.Contains(line))
                {
                    DevMessageReceived?.Invoke(this, line);
                }
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (IOException ex)
            {
                _logger?.LogWarning(ex, "Einzelinstanz: Pipe-Fehler");
            }
        }
    }
}
