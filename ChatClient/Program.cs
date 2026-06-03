using System;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

class Program
{
    static string currentStatus = "[status] total=0 room=main users=0";

    static void Main()
    {
        Console.InputEncoding = Encoding.UTF8;
        Console.OutputEncoding = Encoding.UTF8;

        string host = LoadConfigValue("HOST");
        int port = int.Parse(LoadConfigValue("PORT"));
        string nickname = LoadConfigValue("NICKNAME");
        string currentRoom = "main";
        StringBuilder inputBuffer = new StringBuilder();

        Console.WriteLine("[CLIENT] Config Loaded");
        Console.WriteLine($"[CLIENT] Host : {host}");
        Console.WriteLine($"[CLIENT] Port : {port}");
        Console.WriteLine($"[CLIENT] Nickname : {nickname}");

        try
        {
            TcpClient client = new TcpClient();

            Console.WriteLine("[CLIENT] Connecting...");
            client.Connect(host, port);
            Console.WriteLine("[CLIENT] Connected to server.");

            NetworkStream stream = client.GetStream();

            StreamReader reader = new StreamReader(stream, Encoding.UTF8);
            StreamWriter writer = new StreamWriter(stream, Encoding.UTF8);
            writer.AutoFlush = true;

            // 서버 환영 메시지 수신
            Console.WriteLine($"[SERVER] {reader.ReadLine()}");

            // 닉네임 전송
            writer.WriteLine(nickname);

            // 닉네임 등록 결과 수신
            string? response = reader.ReadLine();
            Console.WriteLine($"[SERVER] {response}");

            if (response != null && response.StartsWith("[ERROR]"))
            {
                Console.WriteLine("[CLIENT] Connection rejected.");
                Console.WriteLine("Press any key to exit...");
                Console.ReadKey(true);
                return;
            }

            // 서버 메시지 계속 수신하는 Task
            Task.Run(() =>
            {
                while (true)
                {
                    string? serverMessage = reader.ReadLine();

                    if (serverMessage == null)
                    {
                        PrintServerMessage(
                            currentRoom,
                            "[CLIENT] Disconnected from server.",
                            inputBuffer.ToString()
                        );
                        break;
                    }

                    if (serverMessage.StartsWith("[status::BOT::"))
                    {
                        lock (consoleLock)
                        {
                            currentStatus = serverMessage;

                            Console.WriteLine();
                            DrawStatusLine();
                            DrawInputLine(currentRoom, inputBuffer.ToString());
                        }

                        continue;
                    }

                    PrintServerMessage(currentRoom, serverMessage, inputBuffer.ToString());
                }
            });

            // 사용자 입력 루프
            while (true)
            {
                lock (consoleLock)
                {
                    DrawInputLine(currentRoom, inputBuffer.ToString());
                }

                while (true)
                {
                    ConsoleKeyInfo key = Console.ReadKey(true);

                    if (key.Key == ConsoleKey.Enter)
                    {
                        string message = inputBuffer.ToString();
                        inputBuffer.Clear();

                        lock (consoleLock)
                        {
                            Console.WriteLine();
                            DrawInputLine(currentRoom, inputBuffer.ToString());
                        }

                        if (string.IsNullOrWhiteSpace(message))
                        {
                            continue;
                        }

                        writer.WriteLine(message);
                    }
                    else if (key.Key == ConsoleKey.Backspace)
                    {
                        if (inputBuffer.Length > 0)
                        {
                            inputBuffer.Remove(inputBuffer.Length - 1, 1);

                            lock (consoleLock)
                            {
                                Console.Write("\b \b");
                            }
                        }
                    }
                    else
                    {
                        inputBuffer.Append(key.KeyChar);

                        lock (consoleLock)
                        {
                            Console.Write(key.KeyChar);
                        }
                    }
                }
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine("[ERROR] Failed to connect.");
            Console.WriteLine(ex.Message);
            Console.WriteLine();
            Console.WriteLine("Press any key to exit...");
            Console.ReadKey(true);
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

    static readonly object consoleLock = new object();

    static void DrawInputLine(string currentRoom, string inputBuffer)
    {
        Console.Write($"[{currentRoom}] > {inputBuffer}");
    }
   
    static void DrawStatusLine()
    {
        Console.WriteLine("--------------------------------------------");
        Console.WriteLine(currentStatus);
        Console.WriteLine("--------------------------------------------");
    }

    static void PrintServerMessage(string currentRoom, string message, string inputBuffer)
    {
        lock (consoleLock)
        {
            int currentLine = Console.CursorTop;

            Console.SetCursorPosition(0, currentLine);
            Console.Write(new string(' ', Console.WindowWidth - 1));
            Console.SetCursorPosition(0, currentLine);

            Console.WriteLine(message);
            DrawStatusLine();

            DrawInputLine(currentRoom, inputBuffer);
        }
    }


}