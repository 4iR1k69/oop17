using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace Lab17
{
    public class MainForm : Form
    {
        private TextBox txtHost, txtPort, txtName, txtMessage;
        private Button btnStartServer, btnConnect, btnDisconnect, btnSend;
        private RichTextBox rtbChat;

        private TcpClient client;
        private NetworkStream stream;
        private Thread receiveThread;
        private string userName;
        private bool isConnected = false;

        private ServerObject server;
        private Thread listenThread;
        private bool isServerRunning = false;

        public MainForm()
        {
            Text = "Lab17";
            Width = 850; Height = 500;
            BackColor = Color.WhiteSmoke;
            SetupUI();
            this.FormClosing += MainForm_FormClosing;
        }

        private void SetupUI()
        {
            Label lblHost = new Label { Text = "IP / Хост:", Left = 10, Top = 15, Width = 60 };
            txtHost = new TextBox { Left = 70, Top = 12, Width = 100, Text = "127.0.0.1" };

            Label lblPort = new Label { Text = "Порт:", Left = 180, Top = 15, Width = 40 };
            txtPort = new TextBox { Left = 220, Top = 12, Width = 50, Text = "8888" };

            Label lblName = new Label { Text = "Ім'я:", Left = 280, Top = 15, Width = 40 };
            txtName = new TextBox { Left = 320, Top = 12, Width = 100, Text = "User" };

            btnStartServer = new Button { Text = "Запустити сервер", Left = 430, Top = 10, Width = 130, BackColor = Color.LightSteelBlue };
            btnConnect = new Button { Text = "Підключитися", Left = 570, Top = 10, Width = 120, BackColor = Color.LightGreen };
            btnDisconnect = new Button { Text = "Відключитися", Left = 700, Top = 10, Width = 120, BackColor = Color.LightCoral, Enabled = false };

            rtbChat = new RichTextBox { Left = 10, Top = 45, Width = 810, Height = 350, ReadOnly = true, BackColor = Color.White };

            txtMessage = new TextBox { Left = 10, Top = 410, Width = 690 };
            btnSend = new Button { Text = "Відправити", Left = 710, Top = 408, Width = 110, Height = 25, Enabled = false };

            Controls.AddRange(new Control[] {
                lblHost, txtHost, lblPort, txtPort, lblName, txtName,
                btnStartServer, btnConnect, btnDisconnect,
                rtbChat, txtMessage, btnSend
            });

            btnStartServer.Click += BtnStartServer_Click;
            btnConnect.Click += BtnConnect_Click;
            btnDisconnect.Click += BtnDisconnect_Click;
            btnSend.Click += BtnSend_Click;
            txtMessage.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter && btnSend.Enabled) BtnSend_Click(s, e); };
        }

        public void LogMessage(string text)
        {
            if (rtbChat.InvokeRequired)
            {
                rtbChat.Invoke(new Action(() => LogMessage(text)));
                return;
            }
            rtbChat.AppendText($"[{DateTime.Now.ToShortTimeString()}] {text}\n");
            rtbChat.ScrollToCaret();
        }

        private void BtnStartServer_Click(object sender, EventArgs e)
        {
            if (isServerRunning) return;
            if (string.IsNullOrWhiteSpace(txtName.Text))
            {
                MessageBox.Show("Введіть ваше ім'я перед запуском!", "Увага", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                int port = int.Parse(txtPort.Text);
                server = new ServerObject(LogMessage);
                listenThread = new Thread(() => server.Listen(port)) { IsBackground = true };
                listenThread.Start();
                isServerRunning = true;
                btnStartServer.Enabled = false;

                Thread.Sleep(200);

                txtHost.Text = "127.0.0.1";
                BtnConnect_Click(null, null);
            }
            catch (Exception ex) { LogMessage("Помилка запуску сервера: " + ex.Message); }
        }

        private void BtnConnect_Click(object sender, EventArgs e)
        {
            if (isConnected) return;
            if (string.IsNullOrWhiteSpace(txtName.Text))
            {
                MessageBox.Show("Введіть ваше ім'я!", "Увага", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            userName = txtName.Text;
            try
            {
                client = new TcpClient();
                client.Connect(txtHost.Text, int.Parse(txtPort.Text));
                stream = client.GetStream();

                byte[] data = Encoding.Unicode.GetBytes(userName);
                stream.Write(data, 0, data.Length);

                receiveThread = new Thread(ReceiveMessage) { IsBackground = true };
                receiveThread.Start();

                isConnected = true;
                btnStartServer.Enabled = false;
                btnConnect.Enabled = false;
                btnDisconnect.Enabled = true;
                btnSend.Enabled = true;
                txtName.ReadOnly = true;
                LogMessage($"Ласкаво просимо, {userName}!");
            }
            catch (Exception ex) { LogMessage("Помилка підключення: " + ex.Message); }
        }

        private void BtnSend_Click(object sender, EventArgs e)
        {
            if (!string.IsNullOrWhiteSpace(txtMessage.Text) && isConnected)
            {
                try
                {
                    string msg = txtMessage.Text;
                    byte[] data = Encoding.Unicode.GetBytes(msg);
                    stream.Write(data, 0, data.Length);

                    LogMessage($"{userName}: {msg}");

                    txtMessage.Clear();
                }
                catch (Exception ex) { LogMessage("Помилка відправки: " + ex.Message); }
            }
        }

        private void ReceiveMessage()
        {
            try
            {
                while (isConnected)
                {
                    byte[] data = new byte[256];
                    StringBuilder builder = new StringBuilder();
                    int bytes = 0;
                    do
                    {
                        bytes = stream.Read(data, 0, data.Length);
                        if (bytes == 0) throw new Exception("Сервер розірвав з'єднання");
                        builder.Append(Encoding.Unicode.GetString(data, 0, bytes));
                    } while (stream.DataAvailable);

                    LogMessage(builder.ToString());
                }
            }
            catch
            {
                if (isConnected) LogMessage("Підключення перервано!");
                Invoke(new Action(ClientDisconnect));
            }
        }

        private void BtnDisconnect_Click(object sender, EventArgs e) => ClientDisconnect();

        private void ClientDisconnect()
        {
            if (!isConnected) return;
            isConnected = false;
            stream?.Close();
            client?.Close();

            if (!isServerRunning) btnStartServer.Enabled = true;

            btnConnect.Enabled = true;
            btnDisconnect.Enabled = false;
            btnSend.Enabled = false;
            txtName.ReadOnly = false;
            LogMessage("Ви відключилися від чату.");
        }

        private void MainForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (isConnected) ClientDisconnect();
            if (isServerRunning) server?.Disconnect();
        }
    }

    public class ServerObject
    {
        private TcpListener tcpListener;
        private List<ClientObject> clients = new List<ClientObject>();
        private Action<string> logAction;

        public ServerObject(Action<string> logger) { logAction = logger; }

        public void AddConnection(ClientObject clientObject) => clients.Add(clientObject);

        public void RemoveConnection(string id)
        {
            ClientObject client = clients.FirstOrDefault(c => c.Id == id);
            if (client != null) clients.Remove(client);
        }

        public void Listen(int port)
        {
            try
            {
                tcpListener = new TcpListener(IPAddress.Any, port);
                tcpListener.Start();
                logAction("Сервер запущено. Очікування підключень...");

                while (true)
                {
                    TcpClient tcpClient = tcpListener.AcceptTcpClient();
                    ClientObject clientObject = new ClientObject(tcpClient, this);
                    Thread clientThread = new Thread(new ThreadStart(clientObject.Process)) { IsBackground = true };
                    clientThread.Start();
                }
            }
            catch (Exception ex) { logAction("Сервер зупинено: " + ex.Message); }
        }

        public void BroadcastMessage(string message, string id)
        {
            byte[] data = Encoding.Unicode.GetBytes(message);
            for (int i = 0; i < clients.Count; i++)
            {
                if (clients[i].Id != id)
                {
                    try { clients[i].Stream.Write(data, 0, data.Length); } catch { }
                }
            }
        }

        public void Disconnect()
        {
            tcpListener?.Stop();
            for (int i = 0; i < clients.Count; i++) clients[i].Close();
            clients.Clear();
        }
    }

    public class ClientObject
    {
        public string Id { get; private set; }
        public NetworkStream Stream { get; private set; }
        private string userName;
        private TcpClient client;
        private ServerObject server;

        public ClientObject(TcpClient tcpClient, ServerObject serverObject)
        {
            Id = Guid.NewGuid().ToString();
            client = tcpClient;
            server = serverObject;
            serverObject.AddConnection(this);
        }

        public void Process()
        {
            try
            {
                Stream = client.GetStream();
                string message = GetMessage();
                userName = message;

                message = $"{userName} увійшов(ла) в чат";
                server.BroadcastMessage(message, this.Id);

                while (true)
                {
                    try
                    {
                        message = GetMessage();
                        if (string.IsNullOrEmpty(message)) break;
                        message = $"{userName}: {message}";
                        server.BroadcastMessage(message, this.Id);
                    }
                    catch
                    {
                        message = $"{userName} покинув(ла) чат";
                        server.BroadcastMessage(message, this.Id);
                        break;
                    }
                }
            }
            catch { }
            finally { server.RemoveConnection(this.Id); Close(); }
        }

        private string GetMessage()
        {
            byte[] data = new byte[256];
            StringBuilder builder = new StringBuilder();
            int bytes = 0;
            do
            {
                bytes = Stream.Read(data, 0, data.Length);
                if (bytes == 0) throw new Exception("Відключився");
                builder.Append(Encoding.Unicode.GetString(data, 0, bytes));
            } while (Stream.DataAvailable);
            return builder.ToString();
        }

        public void Close()
        {
            Stream?.Close();
            client?.Close();
        }
    }

    static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }
}