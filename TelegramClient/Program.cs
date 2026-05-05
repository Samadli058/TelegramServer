using System.Net.Sockets;
using System.Text;

namespace TelegramClient;

public class Program
{
    public static async Task Main()
    {
        try
        {
            TcpClient client = new TcpClient();
            await client.ConnectAsync("127.0.0.1", 5858);

            var stream = client.GetStream();
            var reader = new StreamReader(stream, Encoding.UTF8);
            var writer = new StreamWriter(stream, Encoding.UTF8) { AutoFlush = true };

            _ = Task.Run(async () =>
            {
                while (true)
                {
                    var msg = await reader.ReadLineAsync();
                    if (msg == null) break;

                    if (msg == "START")
                    {
                        Console.WriteLine("\nUsers:");

                        while (true)
                        {
                            var line = await reader.ReadLineAsync();
                            if (line == "END") break;

                            Console.WriteLine(line);
                        }
                    }
                    else
                    {
                        Console.WriteLine(msg);
                    }
                }
            });

            await Task.Delay(200);

            Console.Write("Username: ");
            string username = Console.ReadLine() ?? "";
            await writer.WriteLineAsync(username);

            Console.Write("Email: ");
            string email = Console.ReadLine() ?? "";
            await writer.WriteLineAsync(email);

            while (true)
            {
                Console.WriteLine("\n1. Users\n2. Chat\n0. Exit");
                Console.Write("Select: ");
                string choice = Console.ReadLine() ?? "";

                if (choice == "1")
                {
                    await writer.WriteLineAsync("SHOW_USERS");
                }
                else if (choice == "2")
                {
                    Console.Write("To: ");
                    string to = Console.ReadLine() ?? "";

                    Console.WriteLine("1.Text 2.File 3.Voice");
                    string t = Console.ReadLine() ?? "";

                    string type = "";
                    string content = "";
                    string file = "-";

                    if (t == "1")
                    {
                        type = "text";
                        Console.Write("Text: ");
                        content = Console.ReadLine() ?? "";
                    }
                    else
                    {
                        Console.Write("Path: ");
                        string path = Console.ReadLine() ?? "";

                        if (!File.Exists(path))
                        {
                            Console.WriteLine("File not found");
                            continue;
                        }

                        file = Path.GetFileName(path);
                        content = Convert.ToBase64String(await File.ReadAllBytesAsync(path));
                        type = t == "2" ? "file" : "voice";
                    }

                    string cmd = $"SEND|{to}|{type}|{content}|{file}";
                    await writer.WriteLineAsync(cmd);
                }
                else if (choice == "0")
                {
                    await writer.WriteLineAsync("EXIT");
                    break;
                }
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine("Error: " + ex.Message);
        }
    }
}