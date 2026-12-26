using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace InvertorMonitor
{
    internal sealed class MainForm : Form
    {
        private readonly AppSettings _settings;
        private readonly CloudClient _cloud = new CloudClient();
        private readonly NotifyIcon _tray;
        private readonly System.Windows.Forms.Timer _pollTimer;

        private Panel _loginPanel;
        private Panel _dashPanel;
        private TextBox _emailBox;
        private TextBox _passwordBox;
        private CheckBox _rememberBox;
        private Label _loginError;
        private Button _loginButton;
        private Label _statusTitle;
        private Label _statusHint;
        private PlantItem _currentPlant;
        private Panel _statusCard;
        private Panel _topBar;
        private TableLayoutPanel _cardsPanel;
        private Panel _tabsHost;
        private bool _compact;
        private bool _bannerDragged;
        private Point _bannerDown;
        private MetricCard _socCard;
        private MetricCard _batVoltCard;
        private MetricCard _batTempCard;
        private MetricCard _loadCard;
        private MetricCard _chargeCard;
        private MetricCard _dischargeCard;
        private MetricCard _gridVoltCard;
        private MetricCard _purchaseCard;
        private ListBox _eventList;
        private Button _moreEventsBtn;
        private readonly List<LightEvent> _loadedEvents = new List<LightEvent>();
        private DateTime _eventsAnchor = DateTime.Now;
        private int _eventWeeks = 1;
        private bool _eventsHasOlder;
        private bool _eventsLoading;
        private string _eventSignature = "";
        private DateTime _historyRefreshAt = DateTime.MinValue;
        private TextBox _fieldsBox;
        private TextBox _debugBox;
        private CheckBox _notifyBox;
        private CheckBox _autostartBox;
        private CheckBox _minimizedBox;
        private CheckBox _serviceTabsBox;
        private Button _eventsBtn;
        private Button _lightBtn;
        private Button _fieldsBtn;
        private Button _debugBtn;
        private Button _settingsBtn;
        private Panel _eventsPage;
        private Panel _lightPage;
        private Panel _fieldsPage;
        private Panel _debugPage;
        private Panel _settingsPage;
        private Label _lightValue;
        private Label _lightDate;
        private DateTime _lightDay = DateTime.Today;
        private bool _lightBusy;
        private string _deviceSn = "";
        private object _deviceType = 55;

        private List<PlantInfo> _plants = new List<PlantInfo>();
        private List<DeviceRef> _cachedDevices = new List<DeviceRef>();
        private InverterSnapshot _lastSnap;
        private GridState _stableGrid = GridState.Unknown;
        private GridState _pendingGrid = GridState.Unknown;
        private int _pendingCount;
        private bool _busy;
        private bool _allowClose;
        private bool _started;
        private bool _historyReady;
        private GridState _historyLast = GridState.Unknown;

        private static readonly Color Bg = Color.FromArgb(11, 15, 20);
        private static readonly Color Surface = Color.FromArgb(20, 26, 34);
        private static readonly Color Card = Color.FromArgb(27, 35, 48);
        private static readonly Color TextMain = Color.FromArgb(244, 247, 250);
        private static readonly Color TextMuted = Color.FromArgb(139, 152, 168);
        private static readonly Color Accent = Color.FromArgb(61, 220, 151);
        private static readonly Color Warn = Color.FromArgb(255, 176, 32);
        private static readonly Color Danger = Color.FromArgb(255, 92, 92);

        public MainForm()
        {
            _settings = SettingsStore.Load();
            LightStore.Configure(_settings.ServerUrl, _settings.ServerToken);
            _settings.PollSeconds = 3;
            Text = "Инвертор Powland";
            StartPosition = FormStartPosition.Manual;
            FormBorderStyle = FormBorderStyle.None;
            MinimumSize = new Size(200, 40);
            Size = new Size(392, 520);
            BackColor = Bg;
            ForeColor = TextMain;
            Font = new Font("Segoe UI", 9f);
            Icon = CreateAppIcon(false);
            DoubleBuffered = true;
            Opacity = 0.90;
            TopMost = true;
            ShowInTaskbar = false;
            Location = new Point(
                Screen.PrimaryScreen.WorkingArea.Right - 412,
                Screen.PrimaryScreen.WorkingArea.Top + 24);

            BuildLogin();
            BuildDashboard();
            Controls.Add(_dashPanel);
            Controls.Add(_loginPanel);

            _tray = new NotifyIcon();
            _tray.Icon = Icon;
            _tray.Text = "Инвертор: ожидание данных";
            _tray.Visible = true;
            _tray.DoubleClick += delegate { RestoreFromTray(); };
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Items.Add("Открыть", null, delegate { RestoreFromTray(); });
            menu.Items.Add("Проверить уведомление", null, delegate { ShowToast("Проверка уведомлений", "Так будет выглядеть сообщение о свете."); });
            menu.Items.Add("Выход", null, delegate { _allowClose = true; Close(); });
            _tray.ContextMenuStrip = menu;

            _pollTimer = new System.Windows.Forms.Timer();
            _pollTimer.Interval = 3000;
            _pollTimer.Tick += delegate { BeginPoll(); };

            Load += OnLoaded;
            FormClosing += OnFormClosing;
            Resize += OnResize;
            MouseDown += DragWindow;
            DebugLog.Write("APP start");
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ApplyRoundRegion();
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            ApplyRoundRegion();
        }

        private void ApplyRoundRegion()
        {
            if (Width <= 0 || Height <= 0)
                return;
            using (GraphicsPath path = RoundRect(new Rectangle(0, 0, Width, Height), 18))
                Region = new Region(path);
        }

        private void DragWindow(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left)
                return;
            ReleaseCapture();
            SendMessage(Handle, 0xA1, 0x2, 0);
        }

        private void BannerMouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left)
                return;
            _bannerDragged = false;
            _bannerDown = Cursor.Position;
        }

        private void BannerMouseMove(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left || _bannerDragged)
                return;
            if (Math.Abs(Cursor.Position.X - _bannerDown.X) < 4 && Math.Abs(Cursor.Position.Y - _bannerDown.Y) < 4)
                return;
            _bannerDragged = true;
            ReleaseCapture();
            SendMessage(Handle, 0xA1, 0x2, 0);
        }

        private void BannerMouseUp(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left || _bannerDragged)
                return;
            ToggleCompact();
        }

        private void ToggleCompact()
        {
            _compact = !_compact;
            ApplyCompactLayout();
        }

        private void ApplyCompactLayout()
        {
            if (_topBar == null || _cardsPanel == null || _tabsHost == null || _statusCard == null)
                return;
            Rectangle oldBounds = Bounds;
            Size newSize;
            if (_compact)
            {
                _topBar.Visible = false;
                _cardsPanel.Visible = false;
                _tabsHost.Visible = false;
                _dashPanel.Padding = new Padding(0);
                _statusCard.Dock = DockStyle.Fill;
                newSize = new Size(368, 46);
            }
            else
            {
                _dashPanel.Padding = new Padding(12);
                _statusCard.Dock = DockStyle.Top;
                _statusCard.Height = 46;
                _topBar.Visible = true;
                _cardsPanel.Visible = true;
                _tabsHost.Visible = true;
                newSize = new Size(392, 520);
            }
            Bounds = PlaceOnScreen(oldBounds, newSize);
            ApplyRoundRegion();
        }

        private static Rectangle PlaceOnScreen(Rectangle oldBounds, Size newSize)
        {
            Screen screen = Screen.FromRectangle(oldBounds);
            Rectangle area = screen.WorkingArea;
            int left = oldBounds.Left;
            int top = oldBounds.Top;
            bool anchorRight = oldBounds.Left + oldBounds.Width / 2 >= area.Left + area.Width / 2;
            bool anchorBottom = oldBounds.Top + oldBounds.Height / 2 >= area.Top + area.Height / 2;

            if (anchorRight)
                left = oldBounds.Right - newSize.Width;
            if (anchorBottom)
                top = oldBounds.Bottom - newSize.Height;

            if (left < area.Left)
                left = area.Left;
            if (top < area.Top)
                top = area.Top;
            if (left + newSize.Width > area.Right)
                left = area.Right - newSize.Width;
            if (top + newSize.Height > area.Bottom)
                top = area.Bottom - newSize.Height;
            if (left < area.Left)
                left = area.Left;
            if (top < area.Top)
                top = area.Top;
            return new Rectangle(left, top, newSize.Width, newSize.Height);
        }

        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        private static extern int SendMessage(IntPtr hWnd, int msg, int wParam, int lParam);

        private void OnLoaded(object sender, EventArgs e)
        {
            _emailBox.Text = _settings.Email ?? "";
            _passwordBox.Text = _settings.Password ?? "";
            _rememberBox.Checked = _settings.RememberPassword;
            if (_settings.StartMinimized)
            {
                WindowState = FormWindowState.Minimized;
                Hide();
            }
            if (!string.IsNullOrEmpty(_settings.Email) && !string.IsNullOrEmpty(_settings.Password))
                BeginLogin();
        }

        private void BuildLogin()
        {
            _loginPanel = new Panel();
            _loginPanel.Dock = DockStyle.Fill;
            _loginPanel.BackColor = Bg;

            Panel card = new RoundPanel();
            card.Size = new Size(352, 360);
            card.BackColor = Surface;
            _loginPanel.Controls.Add(card);
            _loginPanel.Resize += delegate
            {
                card.Left = Math.Max(12, (_loginPanel.Width - card.Width) / 2);
                card.Top = Math.Max(12, (_loginPanel.Height - card.Height) / 2);
            };
            card.MouseDown += DragWindow;

            Label title = MakeLabel("Вход в AEC Cloud", 16, FontStyle.Bold, TextMain);
            title.Location = new Point(22, 18);
            title.AutoSize = true;
            card.Controls.Add(title);

            Label hint = MakeLabel("Тот же аккаунт, что в приложении.", 8.5f, FontStyle.Regular, TextMuted);
            hint.Location = new Point(24, 48);
            hint.AutoSize = true;
            card.Controls.Add(hint);

            card.Controls.Add(MakeCaption("Email или аккаунт", 24, 84));
            _emailBox = MakeTextBox(24, 104, 304, false);
            card.Controls.Add(_emailBox);

            card.Controls.Add(MakeCaption("Пароль", 24, 142));
            _passwordBox = MakeTextBox(24, 162, 304, true);
            card.Controls.Add(_passwordBox);

            _rememberBox = new CheckBox();
            _rememberBox.Text = "Запомнить пароль";
            _rememberBox.ForeColor = TextMuted;
            _rememberBox.Location = new Point(24, 202);
            _rememberBox.AutoSize = true;
            _rememberBox.Checked = true;
            card.Controls.Add(_rememberBox);

            _loginButton = MakeButton("Войти", 24, 236, 304, 36);
            _loginButton.Click += delegate { BeginLogin(); };
            card.Controls.Add(_loginButton);

            _loginError = MakeLabel("", 8.5f, FontStyle.Regular, Danger);
            _loginError.Location = new Point(24, 282);
            _loginError.Size = new Size(304, 56);
            card.Controls.Add(_loginError);

            Button hideLogin = MakeChromeButton("×", 356, 8);
            hideLogin.Click += delegate { Hide(); };
            _loginPanel.Controls.Add(hideLogin);
            _loginPanel.MouseDown += DragWindow;

            AcceptButton = _loginButton;
        }

        private void BuildDashboard()
        {
            _dashPanel = new Panel();
            _dashPanel.Dock = DockStyle.Fill;
            _dashPanel.Visible = false;
            _dashPanel.BackColor = Bg;
            _dashPanel.Padding = new Padding(12);

            Panel top = new Panel();
            top.Dock = DockStyle.Top;
            top.Height = 34;
            top.BackColor = Bg;
            top.MouseDown += DragWindow;
            _topBar = top;
            _dashPanel.Controls.Add(top);

            Label title = MakeLabel("Инвертор", 11, FontStyle.Bold, TextMain);
            title.Location = new Point(2, 8);
            title.AutoSize = true;
            title.MouseDown += DragWindow;
            top.Controls.Add(title);

            Button hideBtn = MakeChromeButton("–", 314, 4);
            hideBtn.Click += delegate { Hide(); };
            top.Controls.Add(hideBtn);

            Button closeBtn = MakeChromeButton("×", 340, 4);
            closeBtn.Click += delegate { Hide(); };
            top.Controls.Add(closeBtn);

            _statusCard = new RoundPanel();
            _statusCard.Dock = DockStyle.Top;
            _statusCard.Height = 46;
            _statusCard.BackColor = Color.FromArgb(36, 48, 64);
            _statusCard.Cursor = Cursors.Hand;
            _statusCard.MouseDown += BannerMouseDown;
            _statusCard.MouseMove += BannerMouseMove;
            _statusCard.MouseUp += BannerMouseUp;
            _dashPanel.Controls.Add(_statusCard);
            _statusCard.BringToFront();

            _statusTitle = MakeLabel("Подключение...", 16, FontStyle.Bold, Color.White);
            _statusTitle.Dock = DockStyle.Fill;
            _statusTitle.TextAlign = ContentAlignment.MiddleCenter;
            _statusTitle.Cursor = Cursors.Hand;
            _statusTitle.MouseDown += BannerMouseDown;
            _statusTitle.MouseMove += BannerMouseMove;
            _statusTitle.MouseUp += BannerMouseUp;
            _statusCard.Controls.Add(_statusTitle);

            _statusHint = MakeLabel("", 8, FontStyle.Regular, Color.FromArgb(226, 232, 238));
            _statusHint.Visible = false;

            TableLayoutPanel cards = new TableLayoutPanel();
            _cardsPanel = cards;
            cards.Dock = DockStyle.Top;
            cards.Height = 148;
            cards.ColumnCount = 4;
            cards.RowCount = 2;
            cards.Padding = new Padding(0, 8, 0, 4);
            cards.BackColor = Bg;
            cards.MouseDown += DragWindow;
            for (int i = 0; i < 4; i++)
                cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
            cards.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));
            cards.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));
            _socCard = AddCard(cards, 0, 0, "АКБ, %");
            _batVoltCard = AddCard(cards, 1, 0, "АКБ, В");
            _batTempCard = AddCard(cards, 2, 0, "АКБ, °C");
            _loadCard = AddCard(cards, 3, 0, "Нагрузка");
            _chargeCard = AddCard(cards, 0, 1, "Заряд");
            _dischargeCard = AddCard(cards, 1, 1, "Разряд");
            _gridVoltCard = AddCard(cards, 2, 1, "Сеть, В");
            _purchaseCard = AddCard(cards, 3, 1, "Общ. нагрузка");
            _dashPanel.Controls.Add(cards);
            cards.BringToFront();

            Panel tabsHost = new Panel();
            tabsHost.Dock = DockStyle.Fill;
            tabsHost.BackColor = Bg;
            _tabsHost = tabsHost;
            _dashPanel.Controls.Add(tabsHost);
            tabsHost.BringToFront();

            FlowLayoutPanel tabButtons = new FlowLayoutPanel();
            tabButtons.Dock = DockStyle.Top;
            tabButtons.Height = 30;
            tabButtons.BackColor = Bg;
            tabButtons.WrapContents = false;
            tabsHost.Controls.Add(tabButtons);

            Panel pageHost = new Panel();
            pageHost.Dock = DockStyle.Fill;
            pageHost.BackColor = Surface;
            pageHost.Padding = new Padding(10);
            tabsHost.Controls.Add(pageHost);
            pageHost.BringToFront();

            _eventsPage = MakePage();
            _lightPage = MakePage();
            _fieldsPage = MakePage();
            _debugPage = MakePage();
            _settingsPage = MakePage();
            pageHost.Controls.Add(_settingsPage);
            pageHost.Controls.Add(_debugPage);
            pageHost.Controls.Add(_fieldsPage);
            pageHost.Controls.Add(_lightPage);
            pageHost.Controls.Add(_eventsPage);

            _eventsBtn = MakeTabButton("События");
            _lightBtn = MakeTabButton("История");
            _fieldsBtn = MakeTabButton("Данные");
            _debugBtn = MakeTabButton("Отладка");
            _settingsBtn = MakeTabButton("Настройки");
            tabButtons.Controls.Add(_eventsBtn);
            tabButtons.Controls.Add(_lightBtn);
            tabButtons.Controls.Add(_fieldsBtn);
            tabButtons.Controls.Add(_debugBtn);
            tabButtons.Controls.Add(_settingsBtn);

            _eventsBtn.Click += delegate { ShowMainPage(_eventsPage, _eventsBtn); };
            _lightBtn.Click += delegate { ShowMainPage(_lightPage, _lightBtn); LoadLightDay(_lightDay); };
            _fieldsBtn.Click += delegate { ShowMainPage(_fieldsPage, _fieldsBtn); };
            _debugBtn.Click += delegate { ShowMainPage(_debugPage, _debugBtn); };
            _settingsBtn.Click += delegate { ShowMainPage(_settingsPage, _settingsBtn); };

            _eventList = new ListBox();
            _eventList.Dock = DockStyle.Fill;
            _eventList.BackColor = Surface;
            _eventList.ForeColor = TextMain;
            _eventList.BorderStyle = BorderStyle.None;
            _eventList.Font = new Font("Segoe UI", 8.5f);
            _eventList.IntegralHeight = false;
            _eventList.DrawMode = DrawMode.OwnerDrawFixed;
            _eventList.ItemHeight = 22;
            _eventList.DrawItem += DrawEventItem;
            EnableDoubleBuffer(_eventList);
            _eventsPage.Controls.Add(_eventList);

            _moreEventsBtn = MakeTabButton("Показать за предыдущую неделю");
            _moreEventsBtn.Dock = DockStyle.Bottom;
            _moreEventsBtn.Width = 240;
            _moreEventsBtn.Height = 26;
            _moreEventsBtn.Visible = false;
            _moreEventsBtn.Click += delegate { LoadPreviousEventWeek(); };
            _moreEventsBtn.SizeChanged += delegate
            {
                if (_moreEventsBtn.Width > 0 && _moreEventsBtn.Height > 0)
                {
                    using (GraphicsPath path = RoundRect(new Rectangle(0, 0, _moreEventsBtn.Width, _moreEventsBtn.Height), 10))
                        _moreEventsBtn.Region = new Region(path);
                }
            };
            _eventsPage.Controls.Add(_moreEventsBtn);
            _moreEventsBtn.BringToFront();
            using (GraphicsPath path = RoundRect(new Rectangle(0, 0, 320, 26), 10))
                _moreEventsBtn.Region = new Region(path);

            BuildLightPage(_lightPage);

            _fieldsBox = MakeReadOnlyBox();
            _fieldsPage.Controls.Add(_fieldsBox);

            _debugBox = MakeReadOnlyBox();
            _debugPage.Controls.Add(_debugBox);

            BuildSettingsTab(_settingsPage);
            ApplyServiceTabs();
            ShowMainPage(_eventsPage, _eventsBtn);
        }

        private void BuildLightPage(Panel page)
        {
            _lightValue = MakeLabel("—", 28, FontStyle.Bold, TextMain);
            _lightValue.Location = new Point(12, 10);
            _lightValue.AutoSize = true;
            page.Controls.Add(_lightValue);

            Label caption = MakeLabel("свет за сутки", 9f, FontStyle.Regular, TextMuted);
            caption.Location = new Point(14, 64);
            caption.AutoSize = false;
            caption.Size = new Size(200, 20);
            page.Controls.Add(caption);

            _lightDate = MakeLabel(DateTime.Today.ToString("dd.MM.yyyy"), 9, FontStyle.Regular, TextMain);
            _lightDate.Location = new Point(14, 88);
            _lightDate.AutoSize = false;
            _lightDate.Size = new Size(200, 20);
            page.Controls.Add(_lightDate);

            Button todayBtn = MakeTabButton("Сегодня");
            todayBtn.Location = new Point(12, 118);
            todayBtn.Click += delegate
            {
                _lightDay = DateTime.Today;
                LoadLightDay(_lightDay);
            };
            page.Controls.Add(todayBtn);

            Button calendarBtn = MakeTabButton("Календарь");
            calendarBtn.Location = new Point(98, 118);
            calendarBtn.Click += delegate { OpenCalendar(); };
            page.Controls.Add(calendarBtn);
        }

        private void OpenCalendar()
        {
            CalendarPopup popup = new CalendarPopup(_lightDay);
            popup.Location = new Point(Left + 40, Top + 180);
            popup.ShowDialog(this);
            DateTime? chosen = popup.Chosen;
            if (chosen.HasValue)
            {
                _lightDay = chosen.Value.Date;
                LoadLightDay(_lightDay);
            }
            popup.Dispose();
        }

        private void LoadLightDay(DateTime day)
        {
            if (_lightBusy)
                return;
            _lightDay = day.Date;
            _lightDate.Text = _lightDay.ToString("dd.MM.yyyy");
            _lightValue.Text = "...";
            _lightBusy = true;
            string sn = _deviceSn;
            object type = _deviceType;
            ThreadPool.QueueUserWorkItem(delegate
            {
                int minutes = -1;
                string error = null;
                try
                {
                    if (string.IsNullOrEmpty(sn) && _cachedDevices.Count > 0)
                    {
                        sn = _cachedDevices[0].Sn;
                        type = _cachedDevices[0].Type ?? 55;
                    }
                    if (string.IsNullOrEmpty(sn))
                        throw new InvalidOperationException("Нет устройства");
                    Dictionary<string, object> info = _cloud.GetDeviceBySn(type ?? 55, sn, day);
                    minutes = LightHistory.CountLightMinutes(info, day);
                }
                catch (Exception ex)
                {
                    error = ex.Message;
                }
                BeginInvoke(new Action(delegate
                {
                    _lightBusy = false;
                    if (error != null || minutes < 0)
                        _lightValue.Text = "—";
                    else
                        _lightValue.Text = LightHistory.FormatDuration(minutes);
                }));
            });
        }

        private void ShowMainPage(Panel page, Button active)
        {
            ShowPage(page, active, _eventsBtn, _lightBtn, _fieldsBtn, _debugBtn, _settingsBtn);
        }

        private void ApplyServiceTabs()
        {
            bool show = _settings.ShowServiceTabs;
            _fieldsBtn.Visible = show;
            _debugBtn.Visible = show;
            int width = show ? 68 : 78;
            foreach (Button button in new Button[] { _eventsBtn, _lightBtn, _fieldsBtn, _debugBtn, _settingsBtn })
            {
                button.Width = width;
                using (GraphicsPath path = RoundRect(new Rectangle(0, 0, button.Width, button.Height), 10))
                    button.Region = new Region(path);
            }
            if (!show && (_fieldsPage.Visible || _debugPage.Visible))
                ShowMainPage(_eventsPage, _eventsBtn);
        }

        private void BuildSettingsTab(Panel tab)
        {
            _notifyBox = new CheckBox();
            _notifyBox.Text = "Уведомления Windows о свете";
            _notifyBox.ForeColor = TextMain;
            _notifyBox.AutoSize = true;
            _notifyBox.Location = new Point(16, 18);
            _notifyBox.Checked = _settings.Notifications;
            _notifyBox.CheckedChanged += delegate { SaveUiSettings(); };
            tab.Controls.Add(_notifyBox);

            _autostartBox = new CheckBox();
            _autostartBox.Text = "Запускать вместе с Windows";
            _autostartBox.ForeColor = TextMain;
            _autostartBox.AutoSize = true;
            _autostartBox.Location = new Point(16, 50);
            _autostartBox.Checked = _settings.StartWithWindows;
            _autostartBox.CheckedChanged += delegate { SaveUiSettings(); };
            tab.Controls.Add(_autostartBox);

            _minimizedBox = new CheckBox();
            _minimizedBox.Text = "Запускать свёрнутым в трей";
            _minimizedBox.ForeColor = TextMain;
            _minimizedBox.AutoSize = true;
            _minimizedBox.Location = new Point(16, 82);
            _minimizedBox.Checked = _settings.StartMinimized;
            _minimizedBox.CheckedChanged += delegate { SaveUiSettings(); };
            tab.Controls.Add(_minimizedBox);

            _serviceTabsBox = new CheckBox();
            _serviceTabsBox.Text = "Показывать Данные и Отладку";
            _serviceTabsBox.ForeColor = TextMain;
            _serviceTabsBox.AutoSize = true;
            _serviceTabsBox.Location = new Point(16, 114);
            _serviceTabsBox.Checked = _settings.ShowServiceTabs;
            _serviceTabsBox.CheckedChanged += delegate { SaveUiSettings(); };
            tab.Controls.Add(_serviceTabsBox);

            Label note = MakeLabel(
                "Показатели обновляются каждые 3 секунды.\r\n" +
                "Временный журнал отладки: %AppData%\\InvertorMonitor\\debug.log\r\n" +
                "Закрытие окна сворачивает программу в трей, чтобы уведомления продолжали приходить.",
                9, FontStyle.Regular, TextMuted);
            note.Location = new Point(16, 146);
            note.Size = new Size(340, 72);
            tab.Controls.Add(note);
        }

        private void BeginLogin()
        {
            if (_busy)
                return;
            string email = (_emailBox.Text ?? "").Trim();
            string password = _passwordBox.Text ?? "";
            if (email.Length == 0 || password.Length == 0)
            {
                _loginError.Text = "Введите email и пароль.";
                return;
            }
            _busy = true;
            _loginButton.Enabled = false;
            _loginError.Text = "Вход...";
            DebugLog.Write("LOGIN start");
            ThreadPool.QueueUserWorkItem(delegate
            {
                bool ok = _cloud.Login(email, password);
                List<PlantInfo> plants = null;
                string error = _cloud.LastError;
                if (ok)
                {
                    try { plants = _cloud.GetPlants(); }
                    catch (Exception ex)
                    {
                        ok = false;
                        error = ex.Message;
                    }
                }
                BeginInvoke(new Action(delegate
                {
                    _busy = false;
                    _loginButton.Enabled = true;
                    if (!ok)
                    {
                        DebugLog.Write("LOGIN fail " + error);
                        _loginError.Text = string.IsNullOrEmpty(error) ? "Не удалось войти." : error;
                        _loginPanel.Visible = true;
                        _dashPanel.Visible = false;
                        return;
                    }
                    DebugLog.Write("LOGIN ok plants=" + (plants == null ? 0 : plants.Count));
                    _settings.Email = email;
                    _settings.Password = password;
                    _settings.RememberPassword = _rememberBox.Checked;
                    SettingsStore.Save(_settings);
                    ShowDashboard(plants);
                }));
            });
        }

        private void ShowDashboard(List<PlantInfo> plants)
        {
            _plants = plants ?? new List<PlantInfo>();
            _currentPlant = null;
            int selected = 0;
            for (int i = 0; i < _plants.Count; i++)
            {
                if (!string.IsNullOrEmpty(_settings.PlantId) && _plants[i].Id == _settings.PlantId)
                    selected = i;
            }
            if (_plants.Count > 0)
            {
                _currentPlant = new PlantItem(_plants[selected]);
                _settings.PlantId = _currentPlant.Id;
                SettingsStore.Save(_settings);
            }
            _loginPanel.Visible = false;
            _dashPanel.Visible = true;
            ApplyCompactLayout();
            AcceptButton = null;
            _started = true;
            _cachedDevices.Clear();
            _historyReady = false;
            _historyLast = GridState.Unknown;
            _pollTimer.Interval = 3000;
            _pollTimer.Start();
            LoadHistory();
            BeginPoll();
        }

        private void BeginPoll()
        {
            if (_busy || !_started)
                return;
            if (_currentPlant == null)
            {
                SetBanner(GridState.Unknown, "Нет станции", "");
                return;
            }
            PlantItem plant = _currentPlant;
            _busy = true;
            ThreadPool.QueueUserWorkItem(delegate
            {
                InverterSnapshot snap = null;
                string error = null;
                try
                {
                    snap = PollOnce(plant);
                }
                catch (Exception ex)
                {
                    error = ex.Message;
                    DebugLog.Write("POLL error " + error);
                    if (error != null && error.IndexOf("Сессия истекла", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        if (_cloud.Login(_settings.Email, _settings.Password))
                        {
                            try { snap = PollOnce(plant); error = null; }
                            catch (Exception retry)
                            {
                                error = retry.Message;
                                DebugLog.Write("POLL retry error " + error);
                            }
                        }
                    }
                }
                BeginInvoke(new Action(delegate
                {
                    _busy = false;
                    if (error != null)
                    {
                        SettingsStore.AppendLog("Ошибка: " + error);
                        return;
                    }
                    ApplySnapshot(snap);
                }));
            });
        }

        private InverterSnapshot PollOnce(PlantItem plant)
        {
            string controlSn = "";
            try { controlSn = _cloud.GetHomeControlSn(plant.Id); }
            catch { }

            Dictionary<string, object> home = null;
            try { home = _cloud.GetHomeCountData(plant.Id, controlSn); }
            catch { }

            if (_cachedDevices.Count == 0)
            {
                try { _cachedDevices = _cloud.GetDevices(plant.Id); }
                catch { _cachedDevices = new List<DeviceRef>(); }
                CollectHomeDevices(home, _cachedDevices);
                DebugLog.Write("DEVICES cached=" + _cachedDevices.Count);
            }

            List<Dictionary<string, object>> details = new List<Dictionary<string, object>>();
            foreach (DeviceRef device in _cachedDevices)
            {
                Dictionary<string, object> info = TryGetDevice(device);
                if (info != null)
                {
                    details.Add(info);
                    if (string.IsNullOrEmpty(_deviceSn))
                    {
                        _deviceSn = device.Sn;
                        _deviceType = device.Type ?? 55;
                    }
                }
            }

            if (home == null && details.Count == 0)
                throw new InvalidOperationException(string.IsNullOrEmpty(_cloud.LastError) ? "Облако не вернуло данные инвертора." : _cloud.LastError);

            InverterSnapshot snap = SnapshotBuilder.Build(plant.Name, home, details);
            snap.SourceNote = "AEC Cloud";
            return snap;
        }

        private Dictionary<string, object> TryGetDevice(DeviceRef device)
        {
            if (device == null || string.IsNullOrEmpty(device.Sn))
                return null;
            List<object> types = new List<object>();
            if (device.Type != null)
                types.Add(device.Type);
            types.Add(55);
            types.Add(2);
            types.Add(4);
            types.Add(1);
            foreach (object type in types)
            {
                try
                {
                    Dictionary<string, object> info = _cloud.GetDeviceBySn(type, device.Sn);
                    if (info != null && (JsonUtil.Get(info, "displayMap") != null || JsonUtil.Get(info, "deviceSn") != null))
                    {
                        device.Type = type;
                        return info;
                    }
                }
                catch
                {
                }
            }
            return null;
        }

        private static void CollectHomeDevices(Dictionary<string, object> home, List<DeviceRef> refs)
        {
            if (home == null)
                return;
            AddHomeDevice(home, refs, "deviceSn", "deviceType");
            AddHomeDevice(home, refs, "solarSn", "solarType");
            AddHomeDevice(home, refs, "batSn", "batType");
            AddHomeDevice(home, refs, "systemSn", "deviceType");
        }

        private static void AddHomeDevice(Dictionary<string, object> home, List<DeviceRef> refs, string snKey, string typeKey)
        {
            string sn = JsonUtil.GetString(home, snKey);
            if (string.IsNullOrEmpty(sn))
                return;
            foreach (DeviceRef existing in refs)
            {
                if (string.Equals(existing.Sn, sn, StringComparison.OrdinalIgnoreCase))
                    return;
            }
            DeviceRef d = new DeviceRef();
            d.Sn = sn;
            d.Name = sn;
            d.Type = JsonUtil.Get(home, typeKey);
            refs.Add(d);
        }

        private void ApplySnapshot(InverterSnapshot snap)
        {
            _lastSnap = snap;
            SettingsStore.SaveSnapshot(snap.RawJson);
            SetBanner(snap.Grid, snap.GridTitle, snap.GridSubtitle);
            _socCard.SetValue(SnapshotBuilder.Format(snap.BatterySoc, "%"));
            _batVoltCard.SetValue(SnapshotBuilder.Format(snap.BatteryVoltage, "В"));
            _batTempCard.SetValue(SnapshotBuilder.Format(snap.BatteryTemp, "°C"));
            _loadCard.SetValue(SnapshotBuilder.Format(snap.LoadPower, "Вт"));
            _chargeCard.SetValue(SnapshotBuilder.Format(snap.ChargePower, "Вт"));
            _dischargeCard.SetValue(SnapshotBuilder.Format(snap.DischargePower, "Вт"));
            _gridVoltCard.SetValue(SnapshotBuilder.Format(snap.GridVoltage, "В"));
            _purchaseCard.SetValue(SnapshotBuilder.Format(snap.GridPurchasePower, "Вт"));
            _fieldsBox.Text = SnapshotBuilder.DescribeFields(snap.AllFields);
            _debugBox.Text = DebugLog.ReadTail(20000);
            _debugBox.SelectionStart = _debugBox.Text.Length;
            _debugBox.ScrollToCaret();
            _tray.Text = TrimTray("Инвертор: " + snap.GridTitle + ", АКБ " + SnapshotBuilder.Format(snap.BatterySoc, "%"));
            ConsiderGridChange(snap);
            if ((DateTime.Now - _historyRefreshAt).TotalSeconds >= 15)
                RefreshHistory();
        }

        private void RefreshHistory()
        {
            if (!_historyReady || _eventsLoading)
                return;
            _historyRefreshAt = DateTime.Now;
            _eventsLoading = true;
            int weeks = _eventWeeks;
            DateTime anchor = _eventsAnchor;
            ThreadPool.QueueUserWorkItem(delegate
            {
                List<LightEvent> loaded = new List<LightEvent>();
                bool hasOlder = false;
                LightEvent latest = null;
                for (int week = 0; week < weeks; week++)
                {
                    DateTime to = week == 0 ? DateTime.Now.AddMinutes(1) : anchor.AddDays(-7 * week);
                    DateTime from = anchor.AddDays(-7 * (week + 1));
                    LightHistoryPage page = LightStore.Fetch(from, to);
                    loaded.AddRange(page.Events);
                    if (week == weeks - 1)
                        hasOlder = page.HasOlder;
                    if (week == 0)
                        latest = page.Latest;
                }
                BeginInvoke(new Action(delegate
                {
                    _loadedEvents.Clear();
                    _loadedEvents.AddRange(loaded);
                    _eventsHasOlder = hasOlder;
                    if (latest != null)
                        _historyLast = latest.On ? GridState.On : GridState.Off;
                    RebuildEventList();
                    _eventsLoading = false;
                }));
            });
        }

        private void ConsiderGridChange(InverterSnapshot snap)
        {
            if (snap.Grid == GridState.Unknown)
                return;
            if (_stableGrid == GridState.Unknown)
            {
                _stableGrid = snap.Grid;
                RecordStartupState(snap.Grid);
                return;
            }
            if (snap.Grid == _stableGrid)
            {
                _pendingGrid = GridState.Unknown;
                _pendingCount = 0;
                return;
            }
            if (snap.Grid != _pendingGrid)
            {
                _pendingGrid = snap.Grid;
                _pendingCount = 1;
                return;
            }
            _pendingCount++;
            if (_pendingCount < 2)
                return;

            _stableGrid = snap.Grid;
            _pendingGrid = GridState.Unknown;
            _pendingCount = 0;
            if (snap.Grid == GridState.Off)
            {
                string text = "Нет света. Дом питается от аккумулятора. Заряд АКБ: " + SnapshotBuilder.Format(snap.BatterySoc, "%");
                if (!LightStore.UseServer)
                    AddEvent("Нет света", DateTime.Now, true);
                if (_settings.Notifications)
                    ShowToast("Нет света", text);
            }
            else
            {
                string text = "Есть свет. Городская сеть появилась.";
                if (!LightStore.UseServer)
                    AddEvent("Есть свет", DateTime.Now, true);
                if (_settings.Notifications)
                    ShowToast("Есть свет", text);
            }
            _tray.Icon = CreateAppIcon(snap.Grid == GridState.Off);
            Icon = _tray.Icon;
        }

        private void SetBanner(GridState state, string title, string hint)
        {
            _statusTitle.Text = title;
            if (state == GridState.On)
                _statusCard.BackColor = Color.FromArgb(18, 92, 64);
            else if (state == GridState.Off)
                _statusCard.BackColor = Color.FromArgb(122, 72, 16);
            else
                _statusCard.BackColor = Color.FromArgb(36, 48, 64);
            _statusCard.Invalidate();
        }

        private void RecordStartupState(GridState current)
        {
            if (!_historyReady || current == GridState.Unknown)
                return;
            if (_historyLast == GridState.Unknown)
            {
                _historyLast = current;
                if (!LightStore.UseServer)
                    AddEvent(current == GridState.On ? "Есть свет" : "Нет света", DateTime.Now, true);
                return;
            }
            MaybeRecordMissedChange(current);
        }

        private void MaybeRecordMissedChange(GridState current)
        {
            if (!_historyReady || _historyLast == GridState.Unknown || _historyLast == current)
                return;
            _historyLast = current;
            if (!LightStore.UseServer)
                AddEvent(current == GridState.On ? "Есть свет" : "Нет света", DateTime.Now, true);
            else
                RefreshHistory();
        }

        private void LoadHistory()
        {
            _eventsAnchor = DateTime.Now;
            _eventWeeks = 1;
            _loadedEvents.Clear();
            _eventSignature = "";
            LoadEventWeek(0, true);
        }

        private void LoadPreviousEventWeek()
        {
            if (_eventsLoading || !_eventsHasOlder)
                return;
            LoadEventWeek(_eventWeeks, false);
        }

        private void LoadEventWeek(int weekIndex, bool initial)
        {
            _eventsLoading = true;
            DateTime to = weekIndex == 0 ? _eventsAnchor.AddMinutes(1) : _eventsAnchor.AddDays(-7 * weekIndex);
            DateTime from = _eventsAnchor.AddDays(-7 * (weekIndex + 1));
            ThreadPool.QueueUserWorkItem(delegate
            {
                LightHistoryPage page = LightStore.Fetch(from, to);
                BeginInvoke(new Action(delegate
                {
                    foreach (LightEvent ev in page.Events)
                        _loadedEvents.Add(ev);
                    if (!initial)
                        _eventWeeks = weekIndex + 1;
                    _eventsHasOlder = page.HasOlder;
                    if (initial)
                    {
                        if (page.Latest != null)
                            _historyLast = page.Latest.On ? GridState.On : GridState.Off;
                        _historyReady = true;
                        if (_stableGrid != GridState.Unknown)
                            RecordStartupState(_stableGrid);
                    }
                    RebuildEventList();
                    _eventsLoading = false;
                }));
            });
        }

        private void AddEvent(string text, DateTime at, bool persist)
        {
            LightEvent ev = new LightEvent();
            ev.At = at;
            ev.On = text == "Есть свет";
            _loadedEvents.Insert(0, ev);
            RebuildEventList();
            if (!persist)
                return;
            SettingsStore.AppendLog(text);
            DebugLog.Write("EVENT " + text);
            bool on = ev.On;
            ThreadPool.QueueUserWorkItem(delegate { LightStore.Post(on, at); });
        }

        private void RebuildEventList()
        {
            string signature = BuildEventSignature();
            if (signature == _eventSignature)
                return;
            _eventSignature = signature;
            int top = _eventList.TopIndex;
            _eventList.BeginUpdate();
            _eventList.Items.Clear();
            for (int week = 0; week < _eventWeeks; week++)
            {
                if (week > 0)
                    _eventList.Items.Add(new EventRow(true, WeekTitle(week), false));
                DateTime to = week == 0 ? DateTime.MaxValue : _eventsAnchor.AddDays(-7 * week);
                DateTime from = _eventsAnchor.AddDays(-7 * (week + 1));
                foreach (LightEvent ev in _loadedEvents)
                {
                    if (ev.At < from || ev.At >= to)
                        continue;
                    string line = ev.At.ToString("HH:mm") + " - " + ev.At.ToString("dd.MM") + "   " + (ev.On ? "Есть свет" : "Нет света");
                    _eventList.Items.Add(new EventRow(false, line, ev.On));
                }
            }
            _moreEventsBtn.Visible = _eventsHasOlder;
            if (_moreEventsBtn.Visible)
            {
                using (GraphicsPath path = RoundRect(new Rectangle(0, 0, Math.Max(40, _moreEventsBtn.Width), _moreEventsBtn.Height), 10))
                    _moreEventsBtn.Region = new Region(path);
            }
            if (top < 0)
                top = 0;
            if (_eventList.Items.Count > 0)
                _eventList.TopIndex = Math.Min(top, _eventList.Items.Count - 1);
            _eventList.EndUpdate();
        }

        private string BuildEventSignature()
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            sb.Append(_eventWeeks).Append('|').Append(_eventsHasOlder ? '1' : '0');
            foreach (LightEvent ev in _loadedEvents)
                sb.Append('|').Append(ev.At.Ticks).Append(':').Append(ev.On ? '1' : '0');
            return sb.ToString();
        }

        private static void EnableDoubleBuffer(Control control)
        {
            typeof(Control).InvokeMember(
                "DoubleBuffered",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.SetProperty,
                null,
                control,
                new object[] { true });
        }

        private string WeekTitle(int week)
        {
            DateTime to = _eventsAnchor.AddDays(-7 * week);
            DateTime from = _eventsAnchor.AddDays(-7 * (week + 1));
            return from.ToString("dd.MM") + " – " + to.ToString("dd.MM");
        }

        private void DrawEventItem(object sender, DrawItemEventArgs e)
        {
            e.DrawBackground();
            if (e.Index < 0 || e.Index >= _eventList.Items.Count)
                return;
            EventRow row = _eventList.Items[e.Index] as EventRow;
            string line = row != null ? row.Text : Convert.ToString(_eventList.Items[e.Index]) ?? "";
            if (row != null && row.Separator)
            {
                TextRenderer.DrawText(e.Graphics, line, _eventList.Font, e.Bounds, TextMuted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                return;
            }
            Color color = TextMain;
            if (row != null)
                color = row.On ? Accent : Danger;
            else if (line.IndexOf("Нет света", StringComparison.Ordinal) >= 0)
                color = Danger;
            else if (line.IndexOf("Есть свет", StringComparison.Ordinal) >= 0)
                color = Accent;
            TextRenderer.DrawText(e.Graphics, line, _eventList.Font, e.Bounds, color,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }

        private sealed class EventRow
        {
            public bool Separator;
            public string Text;
            public bool On;

            public EventRow(bool separator, string text, bool on)
            {
                Separator = separator;
                Text = text;
                On = on;
            }

            public override string ToString()
            {
                return Text;
            }
        }

        private void ShowToast(string title, string text)
        {
            bool toastOk = ToastNotifier.Show(title, text);
            if (!toastOk)
            {
                _tray.BalloonTipTitle = title;
                _tray.BalloonTipText = text;
                _tray.BalloonTipIcon = ToolTipIcon.Info;
                _tray.ShowBalloonTip(8000);
                DebugLog.Write("TOAST fallback balloon title=" + title);
            }
        }

        private void SaveUiSettings()
        {
            _settings.Notifications = _notifyBox.Checked;
            _settings.StartWithWindows = _autostartBox.Checked;
            _settings.StartMinimized = _minimizedBox.Checked;
            _settings.ShowServiceTabs = _serviceTabsBox.Checked;
            _settings.PollSeconds = 3;
            SettingsStore.Save(_settings);
            ApplyServiceTabs();
        }

        private void Logout()
        {
            _pollTimer.Stop();
            _started = false;
            _cloud.Token = "";
            _stableGrid = GridState.Unknown;
            _historyReady = false;
            _historyLast = GridState.Unknown;
            _cachedDevices.Clear();
            _dashPanel.Visible = false;
            _compact = false;
            ApplyCompactLayout();
            _loginPanel.Visible = true;
            Size = new Size(392, 520);
            _loginError.Text = "";
        }

        private void OnResize(object sender, EventArgs e)
        {
            if (WindowState == FormWindowState.Minimized)
                Hide();
        }

        private void RestoreFromTray()
        {
            Show();
            WindowState = FormWindowState.Normal;
            Activate();
        }

        private void OnFormClosing(object sender, FormClosingEventArgs e)
        {
            if (!_allowClose && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                WindowState = FormWindowState.Minimized;
                Hide();
                return;
            }
            _pollTimer.Stop();
            _tray.Visible = false;
            _tray.Dispose();
        }

        private MetricCard AddCard(TableLayoutPanel table, int col, int row, string caption)
        {
            MetricCard card = new MetricCard(caption);
            card.Dock = DockStyle.Fill;
            card.Margin = new Padding(3);
            table.Controls.Add(card, col, row);
            return card;
        }

        private static Panel MakePage()
        {
            Panel page = new Panel();
            page.Dock = DockStyle.Fill;
            page.BackColor = Surface;
            page.Visible = false;
            return page;
        }

        private static Button MakeTabButton(string text)
        {
            Button button = new Button();
            button.Text = text;
            button.Width = 78;
            button.Height = 24;
            button.Font = new Font("Segoe UI", 8f);
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderSize = 0;
            button.BackColor = Card;
            button.ForeColor = TextMuted;
            button.Margin = new Padding(0, 4, 8, 4);
            button.Cursor = Cursors.Hand;
            using (GraphicsPath path = RoundRect(new Rectangle(0, 0, button.Width, button.Height), 10))
                button.Region = new Region(path);
            return button;
        }

        private static void ShowPage(Panel page, Button active, params Button[] others)
        {
            page.Visible = true;
            page.BringToFront();
            active.BackColor = Color.FromArgb(46, 124, 246);
            active.ForeColor = Color.White;
            foreach (Button other in others)
            {
                if (other == null || other == active)
                    continue;
                other.BackColor = Card;
                other.ForeColor = TextMuted;
            }
            foreach (Control child in page.Parent.Controls)
            {
                Panel otherPage = child as Panel;
                if (otherPage != null && otherPage != page)
                    otherPage.Visible = false;
            }
        }

        private static TextBox MakeReadOnlyBox()
        {
            TextBox box = new TextBox();
            box.Dock = DockStyle.Fill;
            box.Multiline = true;
            box.ScrollBars = ScrollBars.Both;
            box.ReadOnly = true;
            box.BackColor = Surface;
            box.ForeColor = Color.FromArgb(210, 220, 228);
            box.BorderStyle = BorderStyle.None;
            box.Font = new Font("Consolas", 9.5f);
            return box;
        }

        private static Label MakeLabel(string text, float size, FontStyle style, Color color)
        {
            Label label = new Label();
            label.Text = text;
            label.Font = new Font("Segoe UI", size, style);
            label.ForeColor = color;
            label.BackColor = Color.Transparent;
            return label;
        }

        private static Label MakeCaption(string text, int x, int y)
        {
            Label label = MakeLabel(text, 9, FontStyle.Regular, TextMuted);
            label.Location = new Point(x, y);
            label.AutoSize = true;
            return label;
        }

        private static TextBox MakeTextBox(int x, int y, int width, bool password)
        {
            TextBox box = new TextBox();
            box.Location = new Point(x, y);
            box.Width = width;
            box.BackColor = Color.FromArgb(14, 19, 26);
            box.ForeColor = Color.White;
            box.BorderStyle = BorderStyle.FixedSingle;
            box.UseSystemPasswordChar = password;
            return box;
        }

        private static Button MakeChromeButton(string text, int x, int y)
        {
            Button button = new Button();
            button.Text = text;
            button.Location = new Point(x, y);
            button.Size = new Size(24, 24);
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderSize = 0;
            button.BackColor = Color.FromArgb(32, 40, 52);
            button.ForeColor = TextMuted;
            button.Cursor = Cursors.Hand;
            button.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            return button;
        }

        private static Button MakeButton(string text, int x, int y, int width, int height)
        {
            Button button = new Button();
            button.Text = text;
            button.Location = new Point(x, y);
            button.Size = new Size(width, height);
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderSize = 0;
            button.BackColor = Color.FromArgb(46, 124, 246);
            button.ForeColor = Color.White;
            button.Cursor = Cursors.Hand;
            return button;
        }

        private static string TrimTray(string text)
        {
            if (text == null)
                return "";
            return text.Length <= 63 ? text : text.Substring(0, 63);
        }

        private static Icon CreateAppIcon(bool alert)
        {
            Bitmap bmp = new Bitmap(32, 32);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);
                using (Brush b = new SolidBrush(alert ? Warn : Accent))
                    g.FillEllipse(b, 2, 2, 28, 28);
            }
            return Icon.FromHandle(bmp.GetHicon());
        }

        private sealed class PlantItem
        {
            public readonly string Id;
            public readonly string Name;
            public PlantItem(PlantInfo plant)
            {
                Id = plant.Id;
                Name = string.IsNullOrEmpty(plant.Name) ? plant.Id : plant.Name;
            }
            public override string ToString()
            {
                return Name;
            }
        }

        private sealed class RoundPanel : Panel
        {
            public RoundPanel()
            {
                DoubleBuffered = true;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (GraphicsPath path = RoundRect(new Rectangle(0, 0, Width - 1, Height - 1), 16))
                using (Brush brush = new SolidBrush(BackColor))
                {
                    Region = new Region(path);
                    e.Graphics.FillPath(brush, path);
                }
            }

            protected override void OnResize(EventArgs eventargs)
            {
                base.OnResize(eventargs);
                Invalidate();
            }
        }

        private sealed class MetricCard : Panel
        {
            private readonly Label _caption;
            private readonly System.Windows.Forms.Timer _anim;
            private string _value = "—";
            private string _previous = "—";
            private float _progress = 1f;
            private int _direction = 1;

            public MetricCard(string caption)
            {
                DoubleBuffered = true;
                BackColor = Card;
                _caption = MakeLabel(caption, 7f, FontStyle.Regular, TextMuted);
                _caption.Location = new Point(6, 6);
                _caption.AutoSize = false;
                _caption.Size = new Size(78, 16);
                Controls.Add(_caption);
                _anim = new System.Windows.Forms.Timer();
                _anim.Interval = 16;
                _anim.Tick += delegate
                {
                    _progress += 0.14f;
                    if (_progress >= 1f)
                    {
                        _progress = 1f;
                        _anim.Stop();
                    }
                    Invalidate();
                };
            }

            public void SetValue(string value)
            {
                string next = value ?? "—";
                if (next == _value)
                    return;
                if (_value == "—" || next == "—")
                {
                    _value = next;
                    _previous = next;
                    _progress = 1f;
                    Invalidate();
                    return;
                }
                _previous = _value;
                _value = next;
                _direction = ReadNumber(next) >= ReadNumber(_previous) ? 1 : -1;
                _progress = 0f;
                _anim.Start();
                Invalidate();
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (GraphicsPath path = RoundRect(new Rectangle(0, 0, Width - 1, Height - 1), 10))
                using (Brush brush = new SolidBrush(Card))
                {
                    Region = new Region(path);
                    e.Graphics.FillPath(brush, path);
                }
                Rectangle area = new Rectangle(6, 22, Math.Max(10, Width - 10), 22);
                e.Graphics.SetClip(area);
                using (Font font = new Font("Segoe UI", 12f, FontStyle.Bold))
                using (Brush brush = new SolidBrush(TextMain))
                {
                    if (_progress >= 1f)
                    {
                        e.Graphics.DrawString(_value, font, brush, area.X, area.Y);
                    }
                    else
                    {
                        float travel = area.Height;
                        float oldY = area.Y - _direction * travel * _progress;
                        float newY = area.Y + _direction * travel * (1f - _progress);
                        e.Graphics.DrawString(_previous, font, brush, area.X, oldY);
                        e.Graphics.DrawString(_value, font, brush, area.X, newY);
                    }
                }
                e.Graphics.ResetClip();
            }

            private static double ReadNumber(string text)
            {
                if (string.IsNullOrEmpty(text))
                    return 0;
                string digits = "";
                foreach (char ch in text)
                {
                    if ((ch >= '0' && ch <= '9') || ch == '.' || ch == ',')
                        digits += ch == ',' ? '.' : ch;
                    else if (digits.Length > 0)
                        break;
                }
                double value;
                if (double.TryParse(digits, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out value))
                    return value;
                return 0;
            }
        }

        private static GraphicsPath RoundRect(Rectangle bounds, int radius)
        {
            int d = radius * 2;
            GraphicsPath path = new GraphicsPath();
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
