using System.Diagnostics;
using System.Threading.Channels;
using RetailBalancer;

namespace Dashboard;

public sealed partial class MainForm : Form
{
    private readonly TcpBalancer _proxy;
    private readonly Simulation? _demo;
    private readonly CancellationTokenSource _stop = new();
    private readonly Channel<string> _events = Channel.CreateBounded<string>(
        new BoundedChannelOptions(300) { FullMode = BoundedChannelFullMode.DropOldest });
    private readonly List<Entry> _history = [];
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 250 };
    private readonly ListBox _log = new() { DrawMode = DrawMode.OwnerDrawFixed, BorderStyle = BorderStyle.None, IntegralHeight = false };
    private readonly List<Button> _buttons = [];
    private readonly List<Button> _nodeButtons = [];
    private readonly List<Button> _simulationButtons = [];
    private readonly List<(double Time, int Count)> _samples = [];
    private readonly Panel _scroll = new() { Dock = DockStyle.Fill, AutoScroll = true };
    private readonly Surface _surface = new();
    private ServerStatus[] _nodes;
    private readonly double[] _barFill;
    private readonly System.Windows.Forms.Timer _motion = new() { Interval = 30 };
    private string _healthNote = "";
    private double _noteUntil;
    private bool _running, _light, _paused, _adding;
    private int _range = 60, _filter;
    private float _scale;
    private int _width, _height, _logY;
    private Algorithm _algorithm;
    private readonly Button _least, _round;
    private readonly ToolTip _tips = new();

    private sealed class Surface : Panel
    {
        public Surface() { DoubleBuffered = true; ResizeRedraw = true; }
    }

    public MainForm(Options options) : this(options, null) { }

    internal MainForm(Options options, Simulation? demo)
    {
        _demo = demo;
        _proxy = new TcpBalancer(options);
        _proxy.Log += message => _events.Writer.TryWrite(message);
        _nodes = _proxy.Snapshot();
        _barFill = new double[_nodes.Length];
        _motion.Tick += (_, _) =>
        {
            bool moving = false;
            for (int i = 0; i < _nodes.Length; i++)
            {
                double target = 100.0 * _nodes[i].Active / _nodes[i].Server.MaxConnections;
                double delta = target - _barFill[i];
                if (Math.Abs(delta) < .1) _barFill[i] = target;
                else { _barFill[i] += delta * .28; moving = true; }
            }
            if (!moving) _motion.Stop();
            _surface.Invalidate();
        };
        _algorithm = options.Algorithm;
        Text = demo == null ? "NT106   /   TCP Load Balancer" : "NT106   /   Mô phỏng TCP trên máy này";
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.None;
        MinimumSize = new Size(720, 500);
        var screen = Screen.FromPoint(Cursor.Position).WorkingArea;
        ClientSize = new Size(Math.Min(screen.Width - 40, LogicalToDeviceUnits(1210)),
            Math.Min(screen.Height - 56, LogicalToDeviceUnits(795)));
        Controls.Add(_scroll);
        _scroll.Controls.Add(_surface);
        _surface.Paint += Draw;
        _surface.MouseMove += HoverChart;
        _surface.MouseLeave += (_, _) => { _cursor = -1; _surface.Invalidate(); };
        _surface.Controls.Add(_log);
        _log.DrawItem += DrawEntry;
        _log.AccessibleName = "Nhật ký hoạt động";
        _log.Font = new Font("Segoe UI", 10);

        if (demo == null)
        {
            Command("Mô phỏng", () =>
            {
                try
                {
                    using var simulation = new Simulation();
                    using var window = new MainForm(simulation.Config, simulation);
                    window.ShowDialog(this);
                }
                catch (Exception ex) { MessageBox.Show(this, ex.Message, "Mô phỏng"); }
            });
        }
        else
        {
            foreach (int count in new[] { 10, 50, 100 })
                _simulationButtons.Add(Command("+ " + count, () => AddClients(count)));
            _simulationButtons.Add(Command("− 10", () => demo.Drop(10)));
            _simulationButtons.Add(Command("Ngắt hết", () => demo.Drop(int.MaxValue)));
        }
        var theme = Command("Nền sáng", () => { _light = !_light; ApplyTheme(); });
        theme.AccessibleName = "Đổi giao diện sáng hoặc tối";
        var range = Command("1 phút  ▾", () => { });
        var choices = new ContextMenuStrip();
        foreach (int seconds in new[] { 30, 60, 300 })
        {
            var label = seconds == 30 ? "30 giây" : seconds / 60 + " phút";
            choices.Items.Add(label, null, (_, _) => { _range = seconds; range.Text = label + "  ▾"; _surface.Invalidate(); });
        }
        range.Click += (_, _) => choices.Show(range, 0, range.Height);
        range.Disposed += (_, _) => choices.Dispose();

        _least = Command("Least Connections", () => Switch(Algorithm.LeastConnections));
        _round = Command("Round Robin", () => Switch(Algorithm.RoundRobin));
        for (int i = 0; i < _nodes.Length; i++)
        {
            var index = i;
            var button = Command("Tạm dừng", () => { _proxy.SetEnabled(index, !_proxy.Snapshot()[index].Enabled); RefreshData(); });
            button.AccessibleName = $"Bật hoặc tạm dừng máy chủ {i + 1}";
            _tips.SetToolTip(button, "Chỉ ảnh hưởng các kết nối mới");
            _nodeButtons.Add(button);
        }
        string[] filters = ["Tất cả", "Kết nối", "Hệ thống", "Cảnh báo"];
        var filter = Command(filters[0], () => { });
        filter.Click += (_, _) => { _filter = (_filter + 1) % filters.Length; filter.Text = filters[_filter]; FillLog(); };
        _tips.SetToolTip(filter, "Đổi bộ lọc nhật ký");
        var pause = Command("Tạm giữ", () => { });
        pause.Click += (_, _) =>
        {
            _paused = !_paused;
            pause.Text = _paused ? "Tiếp tục" : "Tạm giữ";
            if (!_paused) FillLog();
        };
        var clear = Command("Xóa", () => { _history.Clear(); _log.Items.Clear(); });

        void Arrange()
        {
            _scale = DeviceDpi / 96f;
            int S(int n) => (int)Math.Round(n * _scale);
            int rows = (_nodes.Length + 2) / 3;
            _logY = 578 + (rows - 1) * 145;
            _height = Math.Max(_logY + 160, (int)(_scroll.ClientSize.Height / _scale));
            _width = Math.Max(990, (int)((_scroll.ClientSize.Width -
                (_scroll.VerticalScroll.Visible ? 0 : S(_height) > _scroll.ClientSize.Height ? SystemInformation.VerticalScrollBarWidth : 0)) / _scale));
            _surface.Size = new Size(S(_width), S(_height));
            void Place(Control c, int x, int y, int w, int h) => c.Bounds = new Rectangle(S(x), S(y), S(w), S(h));
            int right = _width - 26;
            Place(theme, right - 94, 20, 94, 34);
            int x = right - 104;
            if (_demo == null) Place(_buttons[0], x - 112, 20, 112, 34);
            for (int i = _simulationButtons.Count - 1; i >= 0; i--)
            {
                int width = i == 4 ? 88 : 64;
                Place(_simulationButtons[i], x - width, 20, width, 34);
                x -= width + 6;
            }
            Place(range, Split - 112, 193, 92, 28);
            Place(_round, right - 124, 379, 124, 33);
            Place(_least, right - 296, 379, 166, 33);
            for (int i = 0; i < _nodes.Length; i++)
            {
                var r = NodeBox(i);
                Place(_nodeButtons[i], r.Right - 112, r.Bottom - 41, 96, 29);
            }
            Place(filter, right - 284, _logY + 10, 106, 30);
            Place(pause, right - 170, _logY + 10, 88, 30);
            Place(clear, right - 74, _logY + 10, 58, 30);
            Place(_log, 42, _logY + 49, _width - 84, _height - _logY - 82);
            _log.ItemHeight = S(30);
            _surface.Invalidate();
        }
        Resize += (_, _) => Arrange();
        DpiChanged += (_, _) => Arrange();
        _timer.Tick += (_, _) => RefreshData();
        ApplyTheme();
        Arrange();
        Shown += (_, _) => { Arrange(); Run(); };
        FormClosing += (_, e) =>
        {
            if (!_running) return;
            e.Cancel = true;
            Enabled = false;
            _stop.Cancel();
        };
    }

    private Button Command(string text, Action click)
    {
        var button = new Button { Text = text, FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand,
            Font = new Font("Segoe UI Semibold", 9.5f), UseVisualStyleBackColor = false };
        button.FlatAppearance.BorderSize = 0;
        button.Click += (_, _) => click();
        button.SizeChanged += (_, _) =>
        {
            using var path = Rounded(button.ClientRectangle, Math.Min(9, button.Height / 2));
            button.Region = new Region(path);
        };
        _buttons.Add(button);
        _surface.Controls.Add(button);
        return button;
    }

    private void ApplyTheme()
    {
        _scroll.BackColor = _surface.BackColor = Background;
        _log.BackColor = Card;
        foreach (var b in _buttons)
        {
            bool selected = b == (_algorithm == Algorithm.RoundRobin ? _round : _least);
            b.BackColor = selected ? Accent : ButtonColor;
            b.ForeColor = selected ? Background : Ink;
            if (b.AccessibleName == "Đổi giao diện sáng hoặc tối") b.Text = _light ? "Nền tối" : "Nền sáng";
        }
        _surface.Invalidate(true);
    }

    private void Switch(Algorithm algorithm)
    {
        _proxy.SetAlgorithm(algorithm);
        _algorithm = algorithm;
        ApplyTheme();
    }

    private async void AddClients(int count)
    {
        if (_demo == null || _adding || _proxy.ListeningEndpoint is not { } endpoint) return;
        _adding = true;
        RefreshData();
        try
        {
            int added = await _demo.AddAsync(endpoint, count);
            if (added != count && !IsDisposed && Enabled)
                _events.Writer.TryWrite($"[{DateTime.Now:HH:mm:ss}] Mô phỏng đã thêm {added}/{count} kết nối.");
        }
        finally { _adding = false; }
    }

    private async void Run()
    {
        _timer.Start();
        _running = true;
        try { await Task.Run(() => _proxy.RunAsync(_stop.Token)); }
        catch (Exception ex)
        {
            if (_demo == null) Environment.ExitCode = 1;
            MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally { _running = false; Close(); }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _timer.Dispose();
            _motion.Dispose();
            _tips.Dispose();
            _stop.Dispose();
        }
        base.Dispose(disposing);
    }

    private void RefreshData()
    {
        var now = _clock.Elapsed.TotalSeconds;
        var latest = _proxy.Snapshot();
        for (int i = 0; i < latest.Length; i++)
        {
            if (latest[i].Active != _nodes[i].Active) _motion.Start();
            if (latest[i].Healthy != _nodes[i].Healthy && _samples.Count > 0)
            {
                _healthNote = $"Máy chủ {i + 1:00} " + (latest[i].Healthy ? "đã phục hồi" : "mất kết nối");
                _noteUntil = now + 4;
            }
        }
        _nodes = latest;
        if (_samples.Count == 0 || now - _samples[^1].Time >= .9)
        {
            _samples.Add((now, _nodes.Sum(n => n.Active)));
            _samples.RemoveAll(p => p.Time < now - 301);
        }
        for (int i = 0; i < _nodes.Length; i++)
            _nodeButtons[i].Text = _nodes[i].Enabled ? "Tạm dừng" : "Cho phép";
        foreach (var b in _simulationButtons) b.Enabled = !_adding && _proxy.ListeningEndpoint != null;
        bool changed = false;
        for (int i = 0; i < 300 && _events.Reader.TryRead(out var line); i++)
        {
            if (_history.Count >= 300) _history.RemoveAt(0);
            _history.Add(Entry.Parse(line));
            changed = true;
        }
        if (changed && !_paused) FillLog();
        _surface.Invalidate();
    }

    private void FillLog()
    {
        _log.BeginUpdate();
        _log.Items.Clear();
        foreach (var entry in _history.AsEnumerable().Reverse())
            if (_filter == 0 || _filter == entry.Kind) _log.Items.Add(entry);
        _log.EndUpdate();
    }
}
