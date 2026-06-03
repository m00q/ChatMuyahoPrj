using System.IO;
using System.Net.Sockets;

public class ClientSession
{
    public TcpClient Client { get; set; }

    public StreamReader Reader { get; set; }

    public StreamWriter Writer { get; set; }

    public string Nickname { get; set; } = "";

    public string CurrentRoom { get; set; } = "main";
}