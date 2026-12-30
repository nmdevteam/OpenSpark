using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using OpenSpark.Core;

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddWindowsService(o => o.ServiceName = "OpenSpark");
builder.Services.AddSingleton(_ => new Database(Path.Combine(
    Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "OpenSpark", "openspark.db")));
builder.Services.AddHostedService<PipeWorker>();
builder.Build().Run();

sealed class PipeWorker(Database db, ILogger<PipeWorker> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        var status = new Status("Running", DateTime.UtcNow, Environment.MachineName);
        db.Add("Info", "Service started");
        while (!stop.IsCancellationRequested)
        {
            try
            {
                using var pipe = CreatePipe();
                await pipe.WaitForConnectionAsync(stop);
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stop);
                timeout.CancelAfter(TimeSpan.FromSeconds(5));
                var buffer = new byte[64];
                var n = await pipe.ReadAsync(buffer, timeout.Token);
                var request = Encoding.UTF8.GetString(buffer, 0, n).Replace('\0', ' ').Trim();
                if (request.Length > 32) request = "";
                var reply = Encoding.UTF8.GetBytes(Protocol.Handle(request, db, status));
                await pipe.WriteAsync(reply, timeout.Token);
                await pipe.FlushAsync(timeout.Token);
                await Task.Run(pipe.WaitForPipeDrain).WaitAsync(timeout.Token);
            }
            catch (OperationCanceledException) when (stop.IsCancellationRequested) { break; }
            catch (Exception ex)
            {
                log.LogError(ex, "Pipe request failed");
                await Task.Delay(1000, stop);
            }
        }
        db.Add("Info", "Service stopped");
    }

    // Only SYSTEM, administrators and locally logged-on users may connect.
    private static NamedPipeServerStream CreatePipe()
    {
        var security = new PipeSecurity();
        void Allow(IdentityReference id, PipeAccessRights rights) =>
            security.AddAccessRule(new PipeAccessRule(id, rights, AccessControlType.Allow));
        Allow(new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null), PipeAccessRights.FullControl);
        Allow(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null), PipeAccessRights.FullControl);
        Allow(new SecurityIdentifier(WellKnownSidType.InteractiveSid, null), PipeAccessRights.ReadWrite);
        Allow(WindowsIdentity.GetCurrent().User!, PipeAccessRights.FullControl);
        return NamedPipeServerStreamAcl.Create(Protocol.PipeName, PipeDirection.InOut, 1,
            PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 0, 0, security);
    }
}
