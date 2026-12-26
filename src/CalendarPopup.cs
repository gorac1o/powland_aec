using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

namespace InvertorMonitor
{
    internal sealed class CalendarPopup : Form
    {
        private enum ViewMode
        {
            Days,
            Months,
            Years
        }

        private DateTime _month;
        private readonly DateTime _selected;
        private readonly Label _title;
        private readonly Button _prev;
        private readonly Button _next;
        private readonly Panel _grid;
        private ViewMode _mode = ViewMode.Days;
        private int _yearPage;
        public DateTime? Chosen;

        public CalendarPopup(DateTime selected)
        {
            _selected = selected.Date;
            _month = new DateTime(selected.Year, selected.Month, 1);
            _yearPage = selected.Year - (selected.Year % 12);
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            Size = new Size(268, 248);
            BackColor = Color.FromArgb(18, 24, 32);
            Opacity = 0.92;
            DoubleBuffered = true;

            _title = new Label();
            _title.ForeColor = Color.White;
            _title.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
            _title.TextAlign = ContentAlignment.MiddleCenter;
            _title.Location = new Point(48, 10);
            _title.Size = new Size(172, 24);
            _title.Cursor = Cursors.Hand;
            _title.Click += delegate { OpenChooser(); };
            Controls.Add(_title);

            _prev = MakeNav("‹", 12);
            _prev.Click += delegate { Step(-1); };
            Controls.Add(_prev);

            _next = MakeNav("›", 228);
            _next.Click += delegate { Step(1); };
            Controls.Add(_next);

            _grid = new Panel();
            _grid.Location = new Point(10, 42);
            _grid.Size = new Size(248, 196);
            _grid.BackColor = Color.Transparent;
            Controls.Add(_grid);

            Deactivate += delegate { Close(); };
            Load += delegate
            {
                using (GraphicsPath path = RoundRect(new Rectangle(0, 0, Width, Height), 16))
                    Region = new Region(path);
                Build();
            };
        }

        private void OpenChooser()
        {
            if (_mode == ViewMode.Days)
                _mode = ViewMode.Months;
            else if (_mode == ViewMode.Months)
            {
                _yearPage = _month.Year - (_month.Year % 12);
                _mode = ViewMode.Years;
            }
            Build();
        }

        private void Step(int direction)
        {
            if (_mode == ViewMode.Days)
                _month = _month.AddMonths(direction);
            else if (_mode == ViewMode.Months)
                _month = _month.AddYears(direction);
            else
                _yearPage += direction * 12;
            Build();
        }

        private void Build()
        {
            if (_mode == ViewMode.Days)
                BuildDays();
            else if (_mode == ViewMode.Months)
                BuildMonths();
            else
                BuildYears();
        }

        private void BuildDays()
        {
            _grid.Controls.Clear();
            _title.Text = Capitalize(_month.ToString("MMMM yyyy"));

            string[] names = { "Пн", "Вт", "Ср", "Чт", "Пт", "Сб", "Вс" };
            for (int i = 0; i < 7; i++)
            {
                Label head = new Label();
                head.Text = names[i];
                head.ForeColor = Color.FromArgb(150, 164, 176);
                head.Font = new Font("Segoe UI", 8f);
                head.TextAlign = ContentAlignment.MiddleCenter;
                head.Location = new Point(i * 35, 0);
                head.Size = new Size(34, 18);
                _grid.Controls.Add(head);
            }

            int start = ((int)_month.DayOfWeek + 6) % 7;
            int days = DateTime.DaysInMonth(_month.Year, _month.Month);
            for (int day = 1; day <= days; day++)
            {
                int index = start + day - 1;
                int col = index % 7;
                int row = index / 7;
                DateTime date = new DateTime(_month.Year, _month.Month, day);
                Button cell = MakeCell(day.ToString(), col * 35 + 2, 22 + row * 28, 30, 26);
                bool isSelected = date == _selected;
                bool isToday = date == DateTime.Today;
                cell.BackColor = isSelected ? Color.FromArgb(46, 124, 246) : Color.FromArgb(32, 40, 52);
                cell.ForeColor = isToday && !isSelected ? Color.FromArgb(61, 220, 151) : Color.White;
                DateTime chosenDate = date;
                cell.Click += delegate
                {
                    Chosen = chosenDate;
                    DialogResult = DialogResult.OK;
                    Close();
                };
                _grid.Controls.Add(cell);
            }
        }

        private void BuildMonths()
        {
            _grid.Controls.Clear();
            _title.Text = _month.Year.ToString();

            string[] names = { "Янв", "Фев", "Мар", "Апр", "Май", "Июн", "Июл", "Авг", "Сен", "Окт", "Ноя", "Дек" };
            for (int i = 0; i < 12; i++)
            {
                int col = i % 3;
                int row = i / 3;
                int month = i + 1;
                Button cell = MakeCell(names[i], 8 + col * 80, 8 + row * 46, 72, 38);
                bool current = _month.Year == _selected.Year && month == _selected.Month;
                bool shown = month == _month.Month;
                cell.BackColor = shown ? Color.FromArgb(46, 124, 246) : Color.FromArgb(32, 40, 52);
                cell.ForeColor = current && !shown ? Color.FromArgb(61, 220, 151) : Color.White;
                cell.Click += delegate
                {
                    _month = new DateTime(_month.Year, month, 1);
                    _mode = ViewMode.Days;
                    Build();
                };
                _grid.Controls.Add(cell);
            }
        }

        private void BuildYears()
        {
            _grid.Controls.Clear();
            _title.Text = _yearPage + " – " + (_yearPage + 11);

            for (int i = 0; i < 12; i++)
            {
                int col = i % 3;
                int row = i / 3;
                int year = _yearPage + i;
                Button cell = MakeCell(year.ToString(), 8 + col * 80, 8 + row * 46, 72, 38);
                bool current = year == _selected.Year;
                bool shown = year == _month.Year;
                cell.BackColor = shown ? Color.FromArgb(46, 124, 246) : Color.FromArgb(32, 40, 52);
                cell.ForeColor = current && !shown ? Color.FromArgb(61, 220, 151) : Color.White;
                cell.Click += delegate
                {
                    int day = Math.Min(_month.Day, DateTime.DaysInMonth(year, _month.Month));
                    _month = new DateTime(year, _month.Month, day);
                    _mode = ViewMode.Months;
                    Build();
                };
                _grid.Controls.Add(cell);
            }
        }

        private static Button MakeCell(string text, int x, int y, int width, int height)
        {
            Button cell = new Button();
            cell.Text = text;
            cell.Size = new Size(width, height);
            cell.Location = new Point(x, y);
            cell.FlatStyle = FlatStyle.Flat;
            cell.FlatAppearance.BorderSize = 0;
            cell.Font = new Font("Segoe UI", 8.5f);
            cell.Cursor = Cursors.Hand;
            cell.BackColor = Color.FromArgb(32, 40, 52);
            cell.ForeColor = Color.White;
            using (GraphicsPath path = RoundRect(new Rectangle(0, 0, cell.Width, cell.Height), 8))
                cell.Region = new Region(path);
            return cell;
        }

        private static Button MakeNav(string text, int x)
        {
            Button button = new Button();
            button.Text = text;
            button.Location = new Point(x, 8);
            button.Size = new Size(28, 26);
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderSize = 0;
            button.BackColor = Color.FromArgb(32, 40, 52);
            button.ForeColor = Color.White;
            button.Cursor = Cursors.Hand;
            using (GraphicsPath path = RoundRect(new Rectangle(0, 0, button.Width, button.Height), 8))
                button.Region = new Region(path);
            return button;
        }

        private static string Capitalize(string text)
        {
            if (string.IsNullOrEmpty(text))
                return text;
            return char.ToUpper(text[0], CultureInfo.CurrentCulture) + text.Substring(1);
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
