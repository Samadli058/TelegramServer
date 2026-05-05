using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace TelegramServer;

public class User
{
    public string Username { get; set; } = "";
    public string Email { get; set; } = "";
}

public class ChatMessage
{
    public string From { get; set; } = "";
    public string To { get; set; } = "";
    public string Type { get; set; } = "";
    public string Content { get; set; } = "";
    public DateTime Date { get; set; } = DateTime.Now;
}

public class Program
{
    static Dictionary<string, StreamWriter> onlineUsers = new();
    static object locker = new();

    static string usersFile = "users.json";
    static string messagesFile = "messages.json";
    static string emailFile = "email.txt";

    public static async Task Main()
    {
        TcpListener listener = new TcpListener(IPAddress.Any, 5858);
        listener.Start();

        Console.WriteLine("Server started...");

        while (true)
        {
            TcpClient client = await listener.AcceptTcpClientAsync();
            _ = Task.Run(() => HandleClient(client));
        }
    }

    static async Task HandleClient(TcpClient client)
    {
        string currentUser = "";

        try
        {
            var stream = client.GetStream();
            var reader = new StreamReader(stream, Encoding.UTF8);
            var writer = new StreamWriter(stream, Encoding.UTF8) { AutoFlush = true };

            await writer.WriteLineAsync("Enter username:");
            string username = (await reader.ReadLineAsync()) ?? "";

            await writer.WriteLineAsync("Enter email:");
            string email = (await reader.ReadLineAsync()) ?? "";

            if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(email))
            {
                await writer.WriteLineAsync("Username or email cannot be empty.");
                return;
            }

            username = username.Trim();
            email = email.Trim();

            AddUserIfNotExists(username, email);

            lock (locker)
            {
                onlineUsers[username] = writer;
            }

            currentUser = username;

            await writer.WriteLineAsync("Welcome " + username);

            while (true)
            {
                string cmd = (await reader.ReadLineAsync()) ?? "";

                if (cmd == "SHOW_USERS")
                {
                    var users = LoadUsers();

                    await writer.WriteLineAsync("START");

                    foreach (var u in users)
                    {
                        string status;

                        lock (locker)
                        {
                            status = onlineUsers.ContainsKey(u.Username) ? "Online" : "Offline";
                        }

                        await writer.WriteLineAsync(u.Username + " | " + status);
                    }

                    await writer.WriteLineAsync("END");
                }
                else if (cmd.StartsWith("SEND|"))
                {
                    var parts = cmd.Split('|');

                    if (parts.Length < 5)
                    {
                        await writer.WriteLineAsync("Wrong format");
                        continue;
                    }

                    string to = parts[1];
                    string type = parts[2];
                    string content = parts[3];
                    string fileName = parts[4];

                    var msg = new ChatMessage
                    {
                        From = username,
                        To = to,
                        Type = type,
                        Content = type == "text" ? content : fileName
                    };

                    SaveMessage(msg);

                    bool isOnline;
                    StreamWriter? recWriter = null;

                    lock (locker)
                    {
                        isOnline = onlineUsers.TryGetValue(to, out recWriter);
                    }

                    if (isOnline && recWriter != null)
                    {
                        await recWriter.WriteLineAsync(
                            "New message from " + username + ": " +
                            (type == "text" ? content : fileName)
                        );

                        await writer.WriteLineAsync("Sent");
                    }
                    else
                    {
                        var user = LoadUsers().FirstOrDefault(x => x.Username == to);

                        if (user == null)
                        {
                            await writer.WriteLineAsync("User not found");
                            continue;
                        }

                        FakeEmail(user.Email, username, type, fileName);
                        await writer.WriteLineAsync("User offline, email sent");
                    }
                }
                else if (cmd == "EXIT")
                {
                    break;
                }
                else
                {
                    await writer.WriteLineAsync("Unknown command");
                }
            }
        }
        catch { }
        finally
        {
            if (currentUser != "")
            {
                lock (locker)
                {
                    onlineUsers.Remove(currentUser);
                }

                Console.WriteLine(currentUser + " left");
            }

            client.Close();
        }
    }

    static void AddUserIfNotExists(string username, string email)
    {
        var users = LoadUsers();

        if (!users.Any(x => x.Username == username))
        {
            users.Add(new User { Username = username, Email = email });
            File.WriteAllText(usersFile, JsonSerializer.Serialize(users));
        }
    }

    static List<User> LoadUsers()
    {
        if (!File.Exists(usersFile)) return new List<User>();

        var json = File.ReadAllText(usersFile);

        if (string.IsNullOrWhiteSpace(json))
            return new List<User>();

        return JsonSerializer.Deserialize<List<User>>(json) ?? new List<User>();
    }

    static void SaveMessage(ChatMessage msg)
    {
        List<ChatMessage> list;

        if (!File.Exists(messagesFile))
            list = new List<ChatMessage>();
        else
        {
            var json = File.ReadAllText(messagesFile);
            list = string.IsNullOrWhiteSpace(json)
                ? new List<ChatMessage>()
                : JsonSerializer.Deserialize<List<ChatMessage>>(json)!;
        }

        list.Add(msg);
        File.WriteAllText(messagesFile, JsonSerializer.Serialize(list));
    }

    static void FakeEmail(string email, string from, string type, string file)
    {
        string text = "New message from " + from;
        if (type != "text")
            text += " (file: " + file + ")";

        File.AppendAllText(emailFile, text + "\n");
    }
}