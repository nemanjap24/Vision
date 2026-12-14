using System;
using System.Collections.Generic;
using System.Net.Sockets;
using System.Text;

using Vision.Protocol;

namespace Vision.Desktop.Networking;

public sealed class DiscoveryResponder(int framesPort) : IDisposable
{
    private readonly UdpClient _udp = new(Ports.Discovery);
    private readonly CancellationTokenSource _cts = new();

    public void Start() => _ = Task.Run(LoopAsync);

    private async Task LoopAsync()
    {
        var reply = Encoding.UTF8.GetBytes(
            $"{Discovery.ResponsePrefix}{framesPort}|{Environment.MachineName}");

        try
        {
            while (!_cts.IsCancellationRequested)
            {
                var result = await _udp.ReceiveAsync(_cts.Token);
                if (Encoding.UTF8.GetString(result.Buffer) == Discovery.Request)
                    await _udp.SendAsync(reply, reply.Length, result.RemoteEndPoint);
            }
        }
        catch (OperationCanceledException) { }
        catch (ObjectDisposedException) { }
    }

    public void Dispose()
    {
        _cts.Cancel();
        _udp.Dispose();
        _cts.Dispose();
    }
}