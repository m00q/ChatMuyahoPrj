using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Linq;

class Program
{
    static void Main()
    {
        Console.InputEncoding = Encoding.UTF8;
        Console.OutputEncoding = Encoding.UTF8;

        int port = LoadPortFromConfig();

        Console.WriteLine("[SERVER] Config Loaded");
        Console.WriteLine($"[SERVER] Port : {port}");

        TcpListener listener = new TcpListener(IPAddress.Any, port);

        listener.Start();

        Console.WriteLine("[SERVER] Listening...");

        List<ClientSession> clients = new();
        List<string> rooms = new(){"main"};

        while (true)
        {
            TcpClient client = listener.AcceptTcpClient();

            Console.WriteLine(
                $"[SERVER] Client Connected : {client.Client.RemoteEndPoint}"
            );

            NetworkStream stream = client.GetStream();

            StreamReader reader = new StreamReader(stream, Encoding.UTF8);
            StreamWriter writer = new StreamWriter(stream, Encoding.UTF8);
            writer.AutoFlush = true;

            writer.WriteLine("Welcome to ChatMuyaho Server!");

            string? nickname = reader.ReadLine();

            if (string.IsNullOrWhiteSpace(nickname))
            {
                writer.WriteLine("[ERROR] Invalid nickname.");
                client.Close();
                continue;
            }

            bool duplicate = clients.Exists(x => x.Nickname == nickname);

            if (duplicate)
            {
                writer.WriteLine($"[ERROR] Nickname already in use : {nickname}");
                client.Close();
                continue;
            }

            ClientSession session = new ClientSession()
            {
                Client = client,
                Reader = reader,
                Writer = writer,
                Nickname = nickname
            };

            clients.Add(session);
            
            Console.WriteLine($"[SERVER] User Registered : {nickname}");
            writer.WriteLine($"[OK] Nickname registered : {nickname}");
            SendStatusToAll(clients);
            SendUsersToAll(clients);
            SendWelcomeNotice(session);

            SendStatus(session, clients);

            string joinMessage =
                $"[system::BOT::{DateTime.Now:HH:mm:ss}] {nickname}님이 입장했습니다.";

            Console.WriteLine(joinMessage);
            Broadcast(clients, joinMessage);

            Task.Run(() =>
            {
                HandleClient(session, clients, rooms);
            });
        }
    }

    static void HandleClient(ClientSession session, List<ClientSession> clients, List<string> rooms)
    {
        try
        {
            while (true)
            {
                string? message = session.Reader.ReadLine();

                if (message == null)
                {
                    break;
                }

                if (message.StartsWith("/"))
                {
                    HandleCommand(session, clients, rooms, message);
                    continue;
                }

                string formattedMessage =
                    $"[{session.CurrentRoom}::{session.Nickname}::{DateTime.Now:HH:mm:ss}] {message}";

                Console.WriteLine(formattedMessage);

                if (message == "/quit")
                {
                    session.Writer.WriteLine("[system::BOT] 연결을 종료합니다.");
                    break;
                }

                BroadcastRoom(clients, session.CurrentRoom, formattedMessage);


            }
        }
        finally
        {
            clients.Remove(session);
            SendStatusToAll(clients);
            SendUsersToAll(clients);
            session.Client.Close();            

            string leaveMessage =
                $"[system::BOT::{DateTime.Now:HH:mm:ss}] {session.Nickname}님이 퇴장했습니다.";

            Console.WriteLine(leaveMessage);
            Broadcast(clients, leaveMessage);
            SendStatusToAll(clients);
            SendUsersToAll(clients);
        }
    }

    static void Broadcast(List<ClientSession> clients, string message)
    {
        foreach (ClientSession target in clients)
        {
            target.Writer.WriteLine(message);
        }
    }

    static int LoadPortFromConfig()
    {
        string configPath = Path.Combine("options", "config.txt");

        if (!File.Exists(configPath))
        {
            Console.WriteLine("[ERROR] config.txt not found.");
            Console.WriteLine("[ERROR] Server terminated.");
            Console.WriteLine();
            Console.WriteLine("Press any key to exit...");

            Console.ReadKey(true);
            Environment.Exit(1);

            return 0;
        }

        string[] lines = File.ReadAllLines(configPath);

        foreach (string line in lines)
        {
            string trimmed = line.Trim();

            if (trimmed.StartsWith("PORT=", StringComparison.OrdinalIgnoreCase))
            {
                string portText = trimmed.Replace("PORT=", "").Trim();

                if (int.TryParse(portText, out int port))
                {
                    return port;
                }
            }
        }

        Console.WriteLine("[SERVER] PORT setting is invalid. Use default 7777.");

        return 7777;
    }

    
    static void BroadcastRoom(List<ClientSession> clients, string room, string message)
    {
        foreach (ClientSession target in clients)
        {
            if (target.CurrentRoom == room)
            {
                target.Writer.WriteLine(message);
            }
        }
    }

    static void HandleCommand(
        ClientSession session,
        List<ClientSession> clients,
        List<string> rooms,
        string command)
        {
            string[] parts = command.Split(' ', 2);
            string cmd = parts[0].ToLower();
            string arg = parts.Length > 1 ? parts[1].Trim() : "";

            if (cmd == "/?")
            {
                session.Writer.WriteLine("[system::BOT] /?, /users, /rooms, /create 방이름, /join 방이름");
            }
            else if (cmd == "/rooms")
            {
                session.Writer.WriteLine("[system::BOT] Rooms: " + string.Join(", ", rooms));
            }
            else if (cmd == "/users")
            {
                string usersText = string.Join(", ", clients.Select(x => x.Nickname));
                session.Writer.WriteLine("[system::BOT] Users: " + usersText);
            }
            else if (cmd == "/create")
            {
                if (string.IsNullOrWhiteSpace(arg))
                {
                    session.Writer.WriteLine("[ERROR] 방 이름을 입력하세요.");
                    return;
                }

                if (rooms.Contains(arg))
                {
                    session.Writer.WriteLine($"[ERROR] 이미 존재하는 방입니다: {arg}");
                    return;
                }

                rooms.Add(arg);
                session.Writer.WriteLine($"[system::BOT] 방이 생성되었습니다: {arg}");
            }
            else if (cmd == "/join")
            {
                if (!rooms.Contains(arg))
                {
                    session.Writer.WriteLine($"[ERROR] 존재하지 않는 방입니다: {arg}");
                    return;
                }

                string oldRoom = session.CurrentRoom;
                session.CurrentRoom = arg;
                
                SendStatusToAll(clients);
                SendUsersToAll(clients);

                session.Writer.WriteLine($"[system::BOT] {arg} 방에 입장했습니다.");

                BroadcastRoom(
                    clients,
                    oldRoom,
                    $"[system::BOT::{DateTime.Now:HH:mm:ss}] {session.Nickname}님이 {oldRoom} 방을 나갔습니다."
                );

                BroadcastRoom(
                    clients,
                    arg,
                    $"[system::BOT::{DateTime.Now:HH:mm:ss}] {session.Nickname}님이 {arg} 방에 입장했습니다."
                );
                
                
                SendStatus(session, clients);
            }
            else if (cmd == "/w" || cmd == "/whisper")
            {
                string[] whisperParts = arg.Split(' ', 2);

                    if (whisperParts.Length < 2)
                    {
                        session.Writer.WriteLine("[ERROR] 사용법: /w 닉네임 메시지");
                        return;
                    }

                string targetNickname = whisperParts[0];
                string whisperMessage = whisperParts[1];

                ClientSession? target = clients.FirstOrDefault(
                    x => x.Nickname.Equals(targetNickname, StringComparison.OrdinalIgnoreCase)
                );

                    if (target == null)
                    {
                        session.Writer.WriteLine($"[ERROR] 사용자를 찾을 수 없습니다: {targetNickname}");
                        return;
                    }

                    if (target == session)
                    {
                        session.Writer.WriteLine("[ERROR] 자기 자신에게 귓속말할 수 없습니다.");
                        return;
                    }

                target.Writer.WriteLine(
                    $"[whisper::{session.Nickname}::{DateTime.Now:HH:mm:ss}] {whisperMessage}"
                );

                session.Writer.WriteLine(
                    $"[whisper→{target.Nickname}::{DateTime.Now:HH:mm:ss}] {whisperMessage}"
                );
            }
            else
            {
                session.Writer.WriteLine($"[ERROR] Unknown command: {cmd}");
            }
        }

    static void SendStatus(ClientSession session, List<ClientSession> clients)
    {
        int totalUsers = clients.Count;
        int roomUsers = clients.Count(x => x.CurrentRoom == session.CurrentRoom);

        session.Writer.WriteLine(
            $"[status::BOT] total=[{totalUsers}] room=[{session.CurrentRoom}] users=[{roomUsers}]"
        );
    }
    
    static void SendStatusToAll(List<ClientSession> clients)
    {
        foreach (ClientSession session in clients)
        {
            SendStatus(session, clients);
        }
    }
    
    static void SendUsersToAll(List<ClientSession> clients)
    {
        string usersText = "[users] " + string.Join(", ", clients.Select(x => x.Nickname));

        foreach (ClientSession session in clients)
        {
            session.Writer.WriteLine(usersText);
        }
    }
 
    static void SendWelcomeNotice(ClientSession session)
    {
        session.Writer.WriteLine("[system::BOT] ChatMuyaho에 접속했습니다.");
        session.Writer.WriteLine("[system::BOT] ↑ 키로 마지막 메시지를 다시 불러올 수 있습니다.");
        session.Writer.WriteLine("[system::BOT] 도움말 /? 참고.");
    }   


}