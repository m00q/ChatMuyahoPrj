using System;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Linq;

class Program
{
    static readonly object consoleLock = new object();

    static string currentStatus = "[status] total=0 room=main users=0";
    static string currentRoom = "main";

    static readonly Queue<string> chatLog = new Queue<string>();
    static readonly int maxLogLines = 8;

    static StringBuilder inputBuffer = new StringBuilder();

    static bool isRunning = true;
    
    static string lastSentMessage = "";

    static void Main()
    {
        Console.InputEncoding = Encoding.UTF8;
        Console.OutputEncoding = Encoding.UTF8;

        string host = LoadConfigValue("HOST");
        int port = int.Parse(LoadConfigValue("PORT"));
        string nickname = LoadConfigValue("NICKNAME");

        try
        {
            TcpClient client = new TcpClient();

            Console.WriteLine("[CLIENT] Connecting...");
            client.Connect(host, port);

            NetworkStream stream = client.GetStream();

            StreamReader reader = new StreamReader(stream, Encoding.UTF8);
            StreamWriter writer = new StreamWriter(stream, Encoding.UTF8);
            writer.AutoFlush = true;

            AddLog("[CLIENT] Connected to server.");

            string? welcome = reader.ReadLine();
            AddLog($"[SERVER] {welcome}");

            writer.WriteLine(nickname);

            string? response = reader.ReadLine();
            AddLog($"[SERVER] {response}");

            if (response != null && response.StartsWith("[ERROR]"))
            {
                Render();
                Console.WriteLine();
                Console.WriteLine("Press any key to exit...");
                Console.ReadKey(true);
                return;
            }

            Render();

            Task.Run(() =>
            {
                while (isRunning)
                {
                    Render();
                    Thread.Sleep(3000);
                }
            });

            Task.Run(() =>
            {
                while (isRunning)
                {
                    string? serverMessage = reader.ReadLine();

                    if (serverMessage == null)
                    {
                        AddLog("[CLIENT] Disconnected from server.");
                        isRunning = false;
                        Render();
                        break;
                    }

                    if (serverMessage.StartsWith("[status"))
                    {
                        currentStatus = serverMessage;
                        UpdateCurrentRoomFromStatus(serverMessage);
                        Render();
                        continue;
                    }
                    if (serverMessage.StartsWith("[users]"))
                    {
                        continue;
                    }
                    AddLog(serverMessage);
                    Render();
                }
            });

            while (isRunning)
            {
                ConsoleKeyInfo key = Console.ReadKey(true);

                if (key.Key == ConsoleKey.Enter)
                {
                    string message = inputBuffer.ToString();
                    inputBuffer.Clear();

                    Render();

                    if (string.IsNullOrWhiteSpace(message))
                    {
                        continue;
                    }

                    lastSentMessage = message;
                    writer.WriteLine(message);
                }
                else if (key.Key == ConsoleKey.Backspace)
                {
                    if (inputBuffer.Length > 0)
                    {
                        inputBuffer.Remove(inputBuffer.Length - 1, 1);
                    }

                    Render();
                }
                else if (key.Key == ConsoleKey.UpArrow)
                {
                    inputBuffer.Clear();
                    inputBuffer.Append(lastSentMessage);
                    Render();
                }
                else if (!char.IsControl(key.KeyChar))
                {
                    inputBuffer.Append(key.KeyChar);
                    Render();
                }
            }
        }
        catch (Exception ex)
        {
            isRunning = false;

            Console.Clear();
            Console.WriteLine("[ERROR] Failed to connect.");
            Console.WriteLine(ex.Message);
            Console.WriteLine();
            Console.WriteLine("Press any key to exit...");
            Console.ReadKey(true);
        }
    }

    static void AddLog(string message)
    {
        lock (consoleLock)
        {
            chatLog.Enqueue(message);

            while (chatLog.Count > maxLogLines)
            {
                chatLog.Dequeue();
            }
        }
    }

static void Render()
{
    lock (consoleLock)
    {
        Console.Clear();

        Console.ForegroundColor = ConsoleColor.Green;
        Console.WriteLine(currentStatus);

        Console.ForegroundColor = ConsoleColor.DarkGray;
        Console.WriteLine("--------------------------------------------");

        foreach (string line in chatLog)
        {
            if (line.StartsWith("[ERROR]"))
            {
                Console.ForegroundColor = ConsoleColor.Red;
            }
            else if (line.StartsWith("[system"))
            {
                Console.ForegroundColor = ConsoleColor.Yellow;
            }
            else if (line.StartsWith("[whisper"))
            {
                Console.ForegroundColor = ConsoleColor.Cyan;
            }
            else
            {
                Console.ForegroundColor = ConsoleColor.White;
            }

            Console.WriteLine(line);
        }

        Console.ForegroundColor = ConsoleColor.DarkGray;
        Console.WriteLine("--------------------------------------------");

        Console.ForegroundColor = ConsoleColor.White;
        Console.Write($"[{currentRoom}] > {inputBuffer}");

        Console.ResetColor();
    }
}

    static void UpdateCurrentRoomFromStatus(string status)
    {
        string marker = "room=";
        int start = status.IndexOf(marker);

        if (start == -1)
        {
            return;
        }

        start += marker.Length;

        int end = status.IndexOf(' ', start);

        if (end == -1)
        {
            currentRoom = status.Substring(start);
        }
        else
        {
            currentRoom = status.Substring(start, end - start);
        }
    }

    static string LoadConfigValue(string key)
    {
        string configPath = Path.Combine("options", "config.txt");

        if (!File.Exists(configPath))
        {
            Console.WriteLine("[ERROR] config.txt not found.");
            Console.WriteLine("[ERROR] Client terminated.");
            Console.WriteLine();
            Console.WriteLine("Press any key to exit...");

            Console.ReadKey(true);
            Environment.Exit(1);
            return "";
        }

        string[] lines = File.ReadAllLines(configPath);

        foreach (string line in lines)
        {
            string trimmed = line.Trim();

            if (trimmed.StartsWith(key + "=", StringComparison.OrdinalIgnoreCase))
            {
                return trimmed.Substring((key + "=").Length).Trim();
            }
        }

        Console.WriteLine($"[ERROR] {key} setting not found.");
        Console.WriteLine("[ERROR] Client terminated.");
        Console.WriteLine();
        Console.WriteLine("Press any key to exit...");

        Console.ReadKey(true);
        Environment.Exit(1);
        return "";
    }    
    

}