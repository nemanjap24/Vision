using System.Net.Sockets;

using Vision.Protocol;
using Vision.Protocol.Frames;

if (args.Length < 2)
{
    Console.WriteLine("Użycie: Vision.TestSender <adres-ip> <plik.jpg> [port]");
    return;
}

var jpeg = await File.ReadAllBytesAsync(args[1]);

using var client = new TcpClient();
await client.ConnectAsync(args[0], args.Length > 2 ? int.Parse(args[2]) : Ports.Frames);
await using var stream = client.GetStream();

Console.WriteLine("Wysyłam klatki (Ctrl+C kończy)...");
uint number = 0;
while (true)
{
    await FrameWriter.WriteFrameAsync(stream, number++, jpeg);
    await Task.Delay(33); // ok. 30 klatek na sekundę
}