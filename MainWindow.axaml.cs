using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using System;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Media;
using Avalonia.Input;

namespace TcpAvalonia
{
    public partial class MainWindow : Window
    {
        private TcpClient client;
        private NetworkStream stream;
        private string userName;
        public Bitmap img;

        public MainWindow()
        {
            InitializeComponent();
            DataContext = this;
            _ = StartAsync("26.192.39.184", 13000);
            MsgListbox.AutoScrollToSelectedItem = true;
        }

        public class Message
        {
            public string text { get; set; }
            public Brush color { get; set; }
            public Bitmap Image { get; set; }

            public bool IsImage => Image != null;
        }

        public ObservableCollection<Message> messages { get; set; } = new ObservableCollection<Message>();

        public async Task StartAsync(string serverIp, int port)
        {
            try
            {
                client = new TcpClient();
                await client.ConnectAsync(serverIp, port);
                stream = client.GetStream();

                _ = ReceiveMessagesAsync();
            }
            catch (Exception ex)
            {
                await Write($"Ошибка подключения: {ex.Message}", new SolidColorBrush(Avalonia.Media.Color.Parse("#008B8B")));
            }
        }

        public async Task Write(string txt, Brush brush = null)
        {
            if (brush == null)
            {
                brush = new SolidColorBrush(Avalonia.Media.Color.Parse("#000000"));
            }

            // Авалония требует изменения UI-коллекций в основном потоке
            Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                messages.Add(new Message { text = txt, color = brush });
                UpdateChat();
            });
        }

        private async Task ReceiveMessagesAsync()
        {
            try
            {
                byte[] typeBuffer = new byte[1];
                byte[] sizeBufer = new byte[4];

                while (client.Connected)
                {
                    int read = await stream.ReadAsync(typeBuffer, 0, 1);
                    if (read == 0) break;
                    byte type = typeBuffer[0];

                    await stream.ReadExactlyAsync(sizeBufer, 0, 4);
                    int size = BitConverter.ToInt32(sizeBufer, 0);

                    byte[] buffer = new byte[size];
                    await stream.ReadExactlyAsync(buffer, 0, size);

                    if (type == 0)
                    {
                        string message = Encoding.UTF8.GetString(buffer);

                        if (message.StartsWith("*"))
                        {
                            await Write(message, new SolidColorBrush(Color.Parse("#008B8B")));
                        }
                        else if (message.StartsWith("!"))
                        {
                            await Write(message, new SolidColorBrush(Color.Parse("#9b2d30")));
                        }
                        else
                        {
                            await Write(message);
                        }
                    }
                    else if (type == 1)
                    {
                        Bitmap receivedImage;
                        await Write("[Получено изображение]");
                        using (MemoryStream ms = new MemoryStream(buffer))
                        {
                            var image = new Bitmap(ms);

                            Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                            {
                                messages.Add(new Message
                                {
                                    Image = image
                                });

                                UpdateChat();
                            });
                        }
                        // Тут можно восстановить картинку:
                        // using var ms = new MemoryStream(buffer);
                        // var receivedImg = new Bitmap(ms);
                    }
                }
            }
            catch
            {
                await Write("Соединение с сервером потеряно", new SolidColorBrush(Avalonia.Media.Color.Parse("#008B8B")));
            }
        }

        private async void SendBtn_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(InputTB.Text)) return;

            try
            {
                byte[] data = Encoding.UTF8.GetBytes(InputTB.Text);
                byte[] size = BitConverter.GetBytes(data.Length);

                if (string.IsNullOrEmpty(userName))
                {
                    userName = InputTB.Text;

                    await stream.WriteAsync(new byte[] { 0 }, 0, 1);
                    await stream.WriteAsync(size, 0, 4);
                    await stream.WriteAsync(data, 0, data.Length);
                }
                else
                {
                    await Write($"{userName}: {InputTB.Text}");

                    await stream.WriteAsync(new byte[] { 0 }, 0, 1);
                    await stream.WriteAsync(size, 0, 4);
                    await stream.WriteAsync(data, 0, data.Length);
                }
                InputTB.Text = string.Empty;
            }
            catch
            {
                await Write("Не удалось отправить сообщение.", new SolidColorBrush(Avalonia.Media.Color.Parse("#008B8B")));
            }
        }

        private void UpdateChat()
        {
            MsgListbox.ItemsSource = messages;
            MsgListbox.SelectedIndex = messages.Count - 1;
        }

        private void InputTB_KeyDown(object? sender, Avalonia.Input.KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
                SendBtn_Click(sender, e);
        }

        private async void FileBtn_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            OpenFileDialog dialog = new OpenFileDialog
            {
                Title = "Выберите изображение",
                AllowMultiple = false
            };

            dialog.Filters = new List<FileDialogFilter>
            {
                new FileDialogFilter
                {
                    Name = "Изображения",
                    Extensions = new List<string> { "jpg", "jpeg", "png", "bmp" }

                }
            };

            var result = await dialog.ShowAsync(this);
            if (result == null || result.Length == 0) return;

            try
            {
                img = new Bitmap(result[0]);
                await ConvertAndSendBitmap(img);
                await Write("[Вы отправили изображение]");
                messages.Add(new Message
                {
                    Image = img
                });
            }
            catch (Exception ex)
            {
                await Write($"Ошибка отправки файла: {ex.Message}", new SolidColorBrush(Avalonia.Media.Color.Parse("#008B8B")));
            }
        }

        private async Task ConvertAndSendBitmap(Bitmap bm)
        {
            byte[] imgBytes;
            using (MemoryStream ms = new MemoryStream())
            {
                bm.Save(ms);
                imgBytes = ms.ToArray();
            }

            byte[] type = new byte[1] { 1 };
            byte[] size = BitConverter.GetBytes(imgBytes.Length);

            await stream.WriteAsync(type, 0, 1);
            await stream.WriteAsync(size, 0, 4);
            await stream.WriteAsync(imgBytes, 0, imgBytes.Length);
        }
    }
}