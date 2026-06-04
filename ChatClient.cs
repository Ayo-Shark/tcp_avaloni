using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

namespace TcpAvalonia
{
    class ChatClient
    {
        private TcpClient client;
        private NetworkStream stream;
        private string userName;

        public async Task StartAsync(string serverIp, int port)
        {
            try
            {
                client = new TcpClient();
                await client.ConnectAsync(serverIp, port);
                stream = client.GetStream();

                Console.WriteLine("=== ДИАЛОГОВЫЙ ЧАТ ===");

                // Получаем запрос имени от сервера
                byte[] buffer = new byte[1024];
                int bytesRead = await stream.ReadAsync(buffer, 0, buffer.Length);
                Console.Write(Encoding.UTF8.GetString(buffer, 0, bytesRead));

                // Отправляем имя
                userName = Console.ReadLine();
                byte[] nameData = Encoding.UTF8.GetBytes(userName);
                await stream.WriteAsync(nameData, 0, nameData.Length);

                Console.Clear();
                Console.WriteLine($"Вы вошли как {userName}");
                Console.WriteLine("Ожидание собеседника...");
                Console.WriteLine(new string('-', 50));

                // Запускаем прослушивание сообщений
                Task receiveTask = ReceiveMessagesAsync();

                // Отправляем сообщения
                while (true)
                {
                    string message = Console.ReadLine();
                    if (message?.ToLower() == "exit")
                    {
                        break;
                    }

                    if (!string.IsNullOrWhiteSpace(message))
                    {
                        byte[] data = Encoding.UTF8.GetBytes(message);
                        await stream.WriteAsync(data, 0, data.Length);
                    }
                }

                client.Close();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Ошибка: {ex.Message}");
            }
        }

        private async Task ReceiveMessagesAsync()
        {
            byte[] buffer = new byte[1024];

            try
            {
                while (client.Connected)
                {
                    int bytesRead = await stream.ReadAsync(buffer, 0, buffer.Length);
                    if (bytesRead > 0)
                    {
                        string message = Encoding.UTF8.GetString(buffer, 0, bytesRead);

                        // Очищаем текущую строку ввода
                        int currentLineCursor = Console.CursorTop;
                        Console.SetCursorPosition(0, Console.CursorTop);
                        Console.Write(new string(' ', Console.WindowWidth));
                        Console.SetCursorPosition(0, currentLineCursor);

                        // Выводим сообщение
                        Console.WriteLine(message);
                        Console.Write("> ");
                    }
                }
            }
            catch
            {
                Console.WriteLine("\nСоединение с сервером потеряно");
            }
        }

        static async Task Main()
        {
            var client = new ChatClient();
            await client.StartAsync("192.168.10.192", 13000);
        }
    }
}
