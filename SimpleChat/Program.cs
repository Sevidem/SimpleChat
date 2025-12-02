using System;
using System.Drawing;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace SimpleChat
{
    // Главная точка входа приложения
    static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            // Запускаем оба окна
            Application.Run(new MainForm());
        }
    }

    // Главная форма, содержащая обе формы
    public class MainForm : Form
    {
        private ServerWindow serverWindow;
        private ClientWindow clientWindow;

        public MainForm()
        {
            this.Text = "Чат: Сервер и Клиент";
            this.Size = new Size(850, 400);
            this.StartPosition = FormStartPosition.CenterScreen;

            // Создаем и размещаем окна
            serverWindow = new ServerWindow();
            serverWindow.TopLevel = false;
            serverWindow.FormBorderStyle = FormBorderStyle.None;
            serverWindow.Location = new Point(10, 10);
            serverWindow.Size = new Size(400, 350);
            this.Controls.Add(serverWindow);
            serverWindow.Show();

            clientWindow = new ClientWindow();
            clientWindow.TopLevel = false;
            clientWindow.FormBorderStyle = FormBorderStyle.None;
            clientWindow.Location = new Point(420, 10);
            clientWindow.Size = new Size(400, 350);
            this.Controls.Add(clientWindow);
            clientWindow.Show();
        }
    }

    // ===== СЕТЕВАЯ БИБЛИОТЕКА =====
    public class MessageEventArgs : EventArgs
    {
        public string Message { get; set; }
        public MessageEventArgs(string message) => Message = message;
    }

    public enum ChatMode { HumanHuman, HumanComputer, ComputerHuman, ComputerComputer }

    public class NetworkServer
    {
        private TcpListener listener;
        private TcpClient client;
        private NetworkStream stream;
        private Thread receiveThread;
        private bool isRunning;

        public event EventHandler<MessageEventArgs> MessageReceived;
        public bool IsConnected { get; private set; }

        private string[] autoResponses =
        {
            "Привет!",
            "Как дела?",
            "Хорошо!",
            "Что нового?",
            "Интересно...",
            "Понял",
            "Спасибо!",
            "До свидания!"
        };

        public void Start(int port, ChatMode mode)
        {
            listener = new TcpListener(IPAddress.Any, port);
            listener.Start();
            isRunning = true;

            new Thread(() =>
            {
                try
                {
                    client = listener.AcceptTcpClient();
                    stream = client.GetStream();
                    IsConnected = true;

                    // Начинаем прием сообщений
                    receiveThread = new Thread(() => ReceiveMessages(mode));
                    receiveThread.Start();

                    MessageReceived?.Invoke(this, new MessageEventArgs("Клиент подключен"));

                    // Авто-приветствие для некоторых режимов
                    if (mode == ChatMode.ComputerHuman || mode == ChatMode.ComputerComputer)
                    {
                        Thread.Sleep(500);
                        SendAutoResponse();
                    }
                }
                catch (Exception ex)
                {
                    MessageReceived?.Invoke(this, new MessageEventArgs($"Ошибка: {ex.Message}"));
                }
            }).Start();
        }

        private void ReceiveMessages(ChatMode mode)
        {
            byte[] buffer = new byte[1024];

            while (isRunning && IsConnected)
            {
                try
                {
                    if (stream.DataAvailable)
                    {
                        int bytesRead = stream.Read(buffer, 0, buffer.Length);
                        if (bytesRead > 0)
                        {
                            string message = Encoding.UTF8.GetString(buffer, 0, bytesRead);
                            MessageReceived?.Invoke(this, new MessageEventArgs($"Клиент: {message}"));

                            if (message.Trim().ToLower() == "bye")
                            {
                                Disconnect();
                                break;
                            }

                            // Автоответ для некоторых режимов
                            if (mode == ChatMode.HumanComputer || mode == ChatMode.ComputerComputer)
                            {
                                Thread.Sleep(1000);
                                SendAutoResponse();
                            }
                        }
                    }
                    Thread.Sleep(100);
                }
                catch
                {
                    break;
                }
            }
        }

        public void SendMessage(string message)
        {
            if (IsConnected && stream != null)
            {
                byte[] data = Encoding.UTF8.GetBytes(message);
                stream.Write(data, 0, data.Length);
                MessageReceived?.Invoke(this, new MessageEventArgs($"Вы: {message}"));

                if (message.Trim().ToLower() == "bye")
                {
                    Disconnect();
                }
            }
        }

        private void SendAutoResponse()
        {
            if (!IsConnected) return;

            Random rand = new Random();
            string response = autoResponses[rand.Next(autoResponses.Length)];
            SendMessage(response);
        }

        public void Disconnect()
        {
            isRunning = false;
            IsConnected = false;

            stream?.Close();
            client?.Close();
            listener?.Stop();

            MessageReceived?.Invoke(this, new MessageEventArgs("Соединение разорвано"));
        }
    }

    public class NetworkClient
    {
        private TcpClient client;
        private NetworkStream stream;
        private Thread receiveThread;
        private bool isRunning;

        public event EventHandler<MessageEventArgs> MessageReceived;
        public bool IsConnected { get; private set; }

        private string[] autoMessages =
        {
            "Привет, сервер!",
            "Как работа?",
            "Отлично!",
            "Тестовое сообщение",
            "Проверка связи",
            "Все работает",
            "Спасибо!",
            "До свидания!"
        };

        public bool Connect(string ip, int port, ChatMode mode)
        {
            try
            {
                client = new TcpClient();
                client.Connect(ip, port);
                stream = client.GetStream();
                IsConnected = true;
                isRunning = true;

                // Начинаем прием сообщений
                receiveThread = new Thread(() => ReceiveMessages(mode));
                receiveThread.Start();

                MessageReceived?.Invoke(this, new MessageEventArgs($"Подключено к {ip}:{port}"));

                // Авто-сообщение для некоторых режимов
                if (mode == ChatMode.ComputerHuman || mode == ChatMode.ComputerComputer)
                {
                    Thread.Sleep(500);
                    SendAutoMessage();
                }

                return true;
            }
            catch (Exception ex)
            {
                MessageReceived?.Invoke(this, new MessageEventArgs($"Ошибка подключения: {ex.Message}"));
                return false;
            }
        }

        private void ReceiveMessages(ChatMode mode)
        {
            byte[] buffer = new byte[1024];

            while (isRunning && IsConnected)
            {
                try
                {
                    if (stream.DataAvailable)
                    {
                        int bytesRead = stream.Read(buffer, 0, buffer.Length);
                        if (bytesRead > 0)
                        {
                            string message = Encoding.UTF8.GetString(buffer, 0, bytesRead);
                            MessageReceived?.Invoke(this, new MessageEventArgs($"Сервер: {message}"));

                            if (message.Trim().ToLower() == "bye")
                            {
                                Disconnect();
                                break;
                            }

                            // Автоответ для некоторых режимов
                            if (mode == ChatMode.HumanComputer || mode == ChatMode.ComputerComputer)
                            {
                                Thread.Sleep(1000);
                                SendAutoMessage();
                            }
                        }
                    }
                    Thread.Sleep(100);
                }
                catch
                {
                    break;
                }
            }
        }

        public void SendMessage(string message)
        {
            if (IsConnected && stream != null)
            {
                byte[] data = Encoding.UTF8.GetBytes(message);
                stream.Write(data, 0, data.Length);
                MessageReceived?.Invoke(this, new MessageEventArgs($"Вы: {message}"));

                if (message.Trim().ToLower() == "bye")
                {
                    Disconnect();
                }
            }
        }

        private void SendAutoMessage()
        {
            if (!IsConnected) return;

            Random rand = new Random();
            string message = autoMessages[rand.Next(autoMessages.Length)];
            SendMessage(message);
        }

        public void Disconnect()
        {
            isRunning = false;
            IsConnected = false;

            stream?.Close();
            client?.Close();

            MessageReceived?.Invoke(this, new MessageEventArgs("Отключено от сервера"));
        }
    }

    // ===== ФОРМА СЕРВЕРА =====
    public class ServerWindow : Form
    {
        private NetworkServer server;
        private ChatMode currentMode = ChatMode.HumanHuman;

        private TextBox chatBox;
        private TextBox messageBox;
        private Button sendButton;
        private Button startButton;
        private Button stopButton;
        private ComboBox modeCombo;
        private NumericUpDown portBox;

        public ServerWindow()
        {
            this.Text = "Сервер";
            this.Size = new Size(400, 350);
            CreateControls();
            SetupServer();
        }

        private void CreateControls()
        {
            // Панель управления
            Panel controlPanel = new Panel();
            controlPanel.Dock = DockStyle.Top;
            controlPanel.Height = 100;
            controlPanel.BorderStyle = BorderStyle.FixedSingle;

            // Элементы
            Label portLabel = new Label();
            portLabel.Text = "Порт:";
            portLabel.Location = new Point(10, 15);
            portLabel.Size = new Size(40, 20);

            portBox = new NumericUpDown();
            portBox.Location = new Point(50, 12);
            portBox.Size = new Size(80, 20);
            portBox.Minimum = 1024;
            portBox.Maximum = 65535;
            portBox.Value = 8080;

            startButton = new Button();
            startButton.Text = "Запустить";
            startButton.Location = new Point(140, 10);
            startButton.Size = new Size(80, 30);
            startButton.Click += (s, e) => StartServer();

            stopButton = new Button();
            stopButton.Text = "Стоп";
            stopButton.Location = new Point(230, 10);
            stopButton.Size = new Size(70, 30);
            stopButton.Enabled = false;
            stopButton.Click += (s, e) => StopServer();

            modeCombo = new ComboBox();
            modeCombo.Location = new Point(10, 50);
            modeCombo.Size = new Size(250, 25);
            modeCombo.Items.Add("Человек (сервер) - Человек (клиент)");
            modeCombo.Items.Add("Человек (сервер) - Компьютер (клиент)");
            modeCombo.Items.Add("Компьютер (сервер) - Человек (клиент)");
            modeCombo.Items.Add("Компьютер (сервер) - Компьютер (клиент)");
            modeCombo.SelectedIndex = 0;

            // Чат
            chatBox = new TextBox();
            chatBox.Multiline = true;
            chatBox.ReadOnly = true;
            chatBox.ScrollBars = ScrollBars.Vertical;
            chatBox.Dock = DockStyle.Fill;
            chatBox.Font = new Font("Arial", 9);

            // Панель ввода
            Panel inputPanel = new Panel();
            inputPanel.Dock = DockStyle.Bottom;
            inputPanel.Height = 40;

            messageBox = new TextBox();
            messageBox.Location = new Point(10, 8);
            messageBox.Size = new Size(250, 25);
            messageBox.Enabled = false;

            sendButton = new Button();
            sendButton.Text = "Отпр.";
            sendButton.Location = new Point(270, 8);
            sendButton.Size = new Size(60, 25);
            sendButton.Enabled = false;
            sendButton.Click += (s, e) => SendMessage();

            // Добавление элементов
            controlPanel.Controls.Add(portLabel);
            controlPanel.Controls.Add(portBox);
            controlPanel.Controls.Add(startButton);
            controlPanel.Controls.Add(stopButton);
            controlPanel.Controls.Add(modeCombo);

            inputPanel.Controls.Add(messageBox);
            inputPanel.Controls.Add(sendButton);

            this.Controls.Add(chatBox);
            this.Controls.Add(controlPanel);
            this.Controls.Add(inputPanel);

            // Обработка Enter
            messageBox.KeyPress += (sender, e) =>
            {
                if (e.KeyChar == (char)Keys.Enter)
                {
                    SendMessage();
                    e.Handled = true;
                }
            };
        }

        private void SetupServer()
        {
            server = new NetworkServer();
            server.MessageReceived += (sender, e) =>
            {
                this.Invoke(new Action(() => AddMessage(e.Message)));
            };
        }

        private void StartServer()
        {
            try
            {
                currentMode = (ChatMode)modeCombo.SelectedIndex;
                server.Start((int)portBox.Value, currentMode);
                startButton.Enabled = false;
                stopButton.Enabled = true;
                messageBox.Enabled = true;
                sendButton.Enabled = true;
                AddMessage($"Сервер запущен на порту {portBox.Value}");
            }
            catch (Exception ex)
            {
                AddMessage($"Ошибка: {ex.Message}");
            }
        }

        private void StopServer()
        {
            server.Disconnect();
            startButton.Enabled = true;
            stopButton.Enabled = false;
            messageBox.Enabled = false;
            sendButton.Enabled = false;
        }

        private void SendMessage()
        {
            if (!string.IsNullOrWhiteSpace(messageBox.Text))
            {
                server.SendMessage(messageBox.Text);
                messageBox.Clear();
            }
        }

        private void AddMessage(string message)
        {
            chatBox.AppendText($"[{DateTime.Now:HH:mm:ss}] {message}\r\n");
        }
    }

    // ===== ФОРМА КЛИЕНТА =====
    public class ClientWindow : Form
    {
        private NetworkClient client;
        private ChatMode currentMode = ChatMode.HumanHuman;

        private TextBox chatBox;
        private TextBox messageBox;
        private TextBox ipBox;
        private Button sendButton;
        private Button connectButton;
        private Button disconnectButton;
        private ComboBox modeCombo;
        private NumericUpDown portBox;

        public ClientWindow()
        {
            this.Text = "Клиент";
            this.Size = new Size(400, 350);
            CreateControls();
            SetupClient();
        }

        private void CreateControls()
        {
            // Панель подключения
            Panel connectPanel = new Panel();
            connectPanel.Dock = DockStyle.Top;
            connectPanel.Height = 120;
            connectPanel.BorderStyle = BorderStyle.FixedSingle;

            // Элементы
            Label ipLabel = new Label();
            ipLabel.Text = "IP:";
            ipLabel.Location = new Point(10, 15);
            ipLabel.Size = new Size(30, 20);

            ipBox = new TextBox();
            ipBox.Location = new Point(40, 12);
            ipBox.Size = new Size(120, 20);
            ipBox.Text = "127.0.0.1";

            Label portLabel = new Label();
            portLabel.Text = "Порт:";
            portLabel.Location = new Point(170, 15);
            portLabel.Size = new Size(40, 20);

            portBox = new NumericUpDown();
            portBox.Location = new Point(210, 12);
            portBox.Size = new Size(70, 20);
            portBox.Minimum = 1024;
            portBox.Maximum = 65535;
            portBox.Value = 8080;

            connectButton = new Button();
            connectButton.Text = "Подключить";
            connectButton.Location = new Point(10, 45);
            connectButton.Size = new Size(100, 30);
            connectButton.Click += (s, e) => ConnectToServer();

            disconnectButton = new Button();
            disconnectButton.Text = "Отключить";
            disconnectButton.Location = new Point(120, 45);
            disconnectButton.Size = new Size(90, 30);
            disconnectButton.Enabled = false;
            disconnectButton.Click += (s, e) => DisconnectFromServer();

            modeCombo = new ComboBox();
            modeCombo.Location = new Point(10, 85);
            modeCombo.Size = new Size(250, 25);
            modeCombo.Items.Add("Человек (сервер) - Человек (клиент)");
            modeCombo.Items.Add("Человек (сервер) - Компьютер (клиент)");
            modeCombo.Items.Add("Компьютер (сервер) - Человек (клиент)");
            modeCombo.Items.Add("Компьютер (сервер) - Компьютер (клиент)");
            modeCombo.SelectedIndex = 0;

            // Чат
            chatBox = new TextBox();
            chatBox.Multiline = true;
            chatBox.ReadOnly = true;
            chatBox.ScrollBars = ScrollBars.Vertical;
            chatBox.Dock = DockStyle.Fill;
            chatBox.Font = new Font("Arial", 9);

            // Панель ввода
            Panel inputPanel = new Panel();
            inputPanel.Dock = DockStyle.Bottom;
            inputPanel.Height = 40;

            messageBox = new TextBox();
            messageBox.Location = new Point(10, 8);
            messageBox.Size = new Size(250, 25);
            messageBox.Enabled = false;

            sendButton = new Button();
            sendButton.Text = "Отпр.";
            sendButton.Location = new Point(270, 8);
            sendButton.Size = new Size(60, 25);
            sendButton.Enabled = false;
            sendButton.Click += (s, e) => SendMessage();

            // Добавление элементов
            connectPanel.Controls.Add(ipLabel);
            connectPanel.Controls.Add(ipBox);
            connectPanel.Controls.Add(portLabel);
            connectPanel.Controls.Add(portBox);
            connectPanel.Controls.Add(connectButton);
            connectPanel.Controls.Add(disconnectButton);
            connectPanel.Controls.Add(modeCombo);

            inputPanel.Controls.Add(messageBox);
            inputPanel.Controls.Add(sendButton);

            this.Controls.Add(chatBox);
            this.Controls.Add(connectPanel);
            this.Controls.Add(inputPanel);

            // Обработка Enter
            messageBox.KeyPress += (sender, e) =>
            {
                if (e.KeyChar == (char)Keys.Enter)
                {
                    SendMessage();
                    e.Handled = true;
                }
            };
        }

        private void SetupClient()
        {
            client = new NetworkClient();
            client.MessageReceived += (sender, e) =>
            {
                this.Invoke(new Action(() => AddMessage(e.Message)));
            };
        }

        private void ConnectToServer()
        {
            try
            {
                currentMode = (ChatMode)modeCombo.SelectedIndex;
                if (client.Connect(ipBox.Text, (int)portBox.Value, currentMode))
                {
                    connectButton.Enabled = false;
                    disconnectButton.Enabled = true;
                    messageBox.Enabled = true;
                    sendButton.Enabled = true;
                }
            }
            catch (Exception ex)
            {
                AddMessage($"Ошибка: {ex.Message}");
            }
        }

        private void DisconnectFromServer()
        {
            client.Disconnect();
            connectButton.Enabled = true;
            disconnectButton.Enabled = false;
            messageBox.Enabled = false;
            sendButton.Enabled = false;
        }

        private void SendMessage()
        {
            if (!string.IsNullOrWhiteSpace(messageBox.Text))
            {
                client.SendMessage(messageBox.Text);
                messageBox.Clear();
            }
        }

        private void AddMessage(string message)
        {
            chatBox.AppendText($"[{DateTime.Now:HH:mm:ss}] {message}\r\n");
        }
    }
}