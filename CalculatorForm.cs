using System.Drawing;
using System.Globalization;

namespace CalcNet;

public sealed class CalculatorForm : Form
{
    private readonly LcdDisplay _display;
    private decimal _storedValue;
    private string? _pendingOperator;
    private string _currentInput = "0";
    private bool _startNewNumber = true;
    private bool _hasError;

    private static readonly Color BackgroundColor = Color.FromArgb(24, 24, 27);
    private static readonly Color DisplayColor = Color.FromArgb(17, 17, 20);
    private static readonly Color NumberColor = Color.FromArgb(55, 55, 61);
    private static readonly Color FunctionColor = Color.FromArgb(72, 72, 80);
    private static readonly Color OperatorColor = Color.FromArgb(30, 105, 190);
    private static readonly Color EqualsColor = Color.FromArgb(20, 145, 105);

    public CalculatorForm()
    {
        Text = "CalcNet";
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        MinimizeBox = true;
        ClientSize = new Size(340, 470);
        MinimumSize = Size.Empty;
        BackColor = BackgroundColor;
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 12F, FontStyle.Regular);
        KeyPreview = true;

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            BackColor = BackgroundColor,
            Padding = new Padding(12),
            ColumnCount = 1,
            RowCount = 2
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 105));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        Controls.Add(root);

        _display = new LcdDisplay
        {
            Dock = DockStyle.Fill,
            BackColor = DisplayColor,
            ForeColor = Color.FromArgb(174, 255, 126),
            Text = "0",
            Padding = new Padding(12, 10, 16, 10)
        };
        root.Controls.Add(_display, 0, 0);

        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            BackColor = BackgroundColor,
            ColumnCount = 4,
            RowCount = 5,
            Padding = new Padding(0, 10, 0, 0)
        };

        for (var column = 0; column < 4; column++)
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
        for (var row = 0; row < 5; row++)
            grid.RowStyles.Add(new RowStyle(SizeType.Percent, 20F));

        string[,] keys =
        {
            { "7", "8", "9", "÷" },
            { "4", "5", "6", "×" },
            { "1", "2", "3", "−" },
            { "±", "0", ".", "+" },
            { "C", "⌫", "%", "=" }
        };

        for (var row = 0; row < 5; row++)
        {
            for (var column = 0; column < 4; column++)
            {
                var key = keys[row, column];
                var button = CreateButton(key);
                button.Click += (_, _) => HandleKey(key);
                grid.Controls.Add(button, column, row);
            }
        }

        root.Controls.Add(grid, 0, 1);
        KeyDown += HandleKeyboard;
    }

    private static Button CreateButton(string text)
    {
        var isDigit = text.Length == 1 && char.IsDigit(text[0]);
        var color = text == "=" ? EqualsColor
            : text is "+" or "−" or "×" or "÷" ? OperatorColor
            : isDigit || text == "." ? NumberColor
            : FunctionColor;

        return new Button
        {
            Text = text,
            Dock = DockStyle.Fill,
            Margin = new Padding(4),
            FlatStyle = FlatStyle.Flat,
            BackColor = color,
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 15F, FontStyle.Regular),
            Cursor = Cursors.Hand,
            TabStop = false,
            UseVisualStyleBackColor = false
        }.Also(button => button.FlatAppearance.BorderSize = 0);
    }

    private void HandleKey(string key)
    {
        if (key.Length == 1 && char.IsDigit(key[0]))
        {
            EnterDigit(key);
            return;
        }

        switch (key)
        {
            case ".": EnterDecimalPoint(); break;
            case "C": Clear(); break;
            case "⌫": Backspace(); break;
            case "±": ToggleSign(); break;
            case "%": ApplyPercent(); break;
            case "+": case "−": case "×": case "÷":
                SetOperator(key);
                break;
            case "=": CalculateResult(); break;
        }
    }

    private void EnterDigit(string digit)
    {
        if (_hasError)
            Clear();

        if (_startNewNumber)
        {
            _currentInput = digit;
            _startNewNumber = false;
        }
        else if (_currentInput.Replace("-", "").Length < 15)
        {
            _currentInput = _currentInput == "0" ? digit : _currentInput + digit;
        }

        UpdateDisplay();
    }

    private void EnterDecimalPoint()
    {
        if (_hasError)
            Clear();

        if (_startNewNumber)
        {
            _currentInput = "0.";
            _startNewNumber = false;
        }
        else if (!_currentInput.Contains('.'))
        {
            _currentInput += ".";
        }

        UpdateDisplay();
    }

    private void SetOperator(string op)
    {
        if (_hasError)
            return;

        if (_pendingOperator is not null && !_startNewNumber)
        {
            if (!TryCalculate())
                return;
        }
        else
        {
            _storedValue = ParseCurrent();
        }

        _pendingOperator = op;
        _startNewNumber = true;
    }

    private void CalculateResult()
    {
        if (_hasError || _pendingOperator is null)
            return;

        if (TryCalculate())
        {
            _pendingOperator = null;
            _startNewNumber = true;
        }
    }

    private bool TryCalculate()
    {
        var right = ParseCurrent();

        try
        {
            _storedValue = _pendingOperator switch
            {
                "+" => _storedValue + right,
                "−" => _storedValue - right,
                "×" => _storedValue * right,
                "÷" when right != 0 => _storedValue / right,
                "÷" => throw new DivideByZeroException(),
                _ => right
            };

            _currentInput = FormatNumber(_storedValue);
            UpdateDisplay();
            return true;
        }
        catch (DivideByZeroException)
        {
            ShowError("Cannot divide by zero");
            return false;
        }
        catch (OverflowException)
        {
            ShowError("Number too large");
            return false;
        }
    }

    private void ApplyPercent()
    {
        if (_hasError)
            return;

        var value = ParseCurrent() / 100m;
        _currentInput = FormatNumber(value);
        _startNewNumber = false;
        UpdateDisplay();
    }

    private void ToggleSign()
    {
        if (_hasError || ParseCurrent() == 0)
            return;

        _currentInput = _currentInput.StartsWith('-')
            ? _currentInput[1..]
            : "-" + _currentInput;
        UpdateDisplay();
    }

    private void Backspace()
    {
        if (_hasError)
        {
            Clear();
            return;
        }

        if (_startNewNumber)
            return;

        if (_currentInput.Length <= 1 ||
            (_currentInput.Length == 2 && _currentInput.StartsWith('-')))
            _currentInput = "0";
        else
            _currentInput = _currentInput[..^1];

        UpdateDisplay();
    }

    private void Clear()
    {
        _storedValue = 0;
        _pendingOperator = null;
        _currentInput = "0";
        _startNewNumber = true;
        _hasError = false;
        UpdateDisplay();
    }

    private decimal ParseCurrent() =>
        decimal.Parse(_currentInput, CultureInfo.InvariantCulture);

    private static string FormatNumber(decimal value) =>
        value.ToString("G", CultureInfo.InvariantCulture);

    private void ShowError(string message)
    {
        _currentInput = "0";
        _pendingOperator = null;
        _startNewNumber = true;
        _hasError = true;
        _display.Text = message;
    }

    private void UpdateDisplay() => _display.Text = _currentInput;

    private void HandleKeyboard(object? sender, KeyEventArgs e)
    {
        var code = (int)e.KeyCode;
        string? key;

        if (code >= (int)Keys.D0 && code <= (int)Keys.D9)
            key = (code - (int)Keys.D0).ToString();
        else if (code >= (int)Keys.NumPad0 && code <= (int)Keys.NumPad9)
            key = (code - (int)Keys.NumPad0).ToString();
        else
            key = e.KeyCode switch
            {
                Keys.Add => "+",
                Keys.Subtract => "−",
                Keys.Multiply => "×",
                Keys.Divide => "÷",
                Keys.Decimal or Keys.OemPeriod => ".",
                Keys.Enter => "=",
                Keys.Back => "⌫",
                Keys.Escape or Keys.Delete => "C",
                _ => null
            };

        if (key is null && e.KeyCode == Keys.OemMinus) key = "−";
        if (key is null && e.KeyCode == Keys.Oemplus)
            key = e.Shift ? "+" : null;

        if (key is not null)
        {
            HandleKey(key);
            e.Handled = true;
            e.SuppressKeyPress = true;
        }
    }
}

internal static class ControlExtensions
{
    public static T Also<T>(this T value, Action<T> action)
    {
        action(value);
        return value;
    }
}


/// <summary>
/// LCD-style seven-segment display used by the calculator.
/// </summary>
internal sealed class LcdDisplay : Control
{
    private static readonly Color LitColor = Color.FromArgb(174, 255, 126);
    private static readonly Color UnlitColor = Color.FromArgb(43, 61, 39);

    public LcdDisplay()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Font = new Font("Segoe UI", 18F, FontStyle.Bold);
    }

    protected override void OnTextChanged(EventArgs e)
    {
        base.OnTextChanged(e);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

        var value = Text ?? "0";
        if (value.Length == 0) value = "0";

        if (value.Any(c => !char.IsDigit(c) && c != '.' && c != '-'))
        {
            using var errorFont = new Font("Segoe UI", 17F, FontStyle.Bold);
            using var errorBrush = new SolidBrush(ForeColor);
            var errorSize = e.Graphics.MeasureString(value, errorFont);
            e.Graphics.DrawString(value, errorFont, errorBrush,
                Math.Max(Padding.Left, Width - Padding.Right - errorSize.Width),
                (Height - errorSize.Height) / 2);
            return;
        }

        const float digitWidth = 34f;
        const float digitHeight = 58f;
        const float gap = 7f;
        const float thickness = 5f;
        var totalWidth = value.Sum(c => c == '.' ? 9f : digitWidth + gap) - gap;
        var scale = Math.Min(1f, (Width - Padding.Horizontal) / Math.Max(1f, totalWidth));
        var w = digitWidth * scale;
        var h = digitHeight * scale;
        var t = thickness * scale;
        var spacing = gap * scale;
        var x = Width - Padding.Right - totalWidth * scale;
        var y = (Height - h) / 2f;

        foreach (var character in value)
        {
            if (character == '.')
            {
                using var dotBrush = new SolidBrush(LitColor);
                var dotSize = Math.Max(3f, t);
                e.Graphics.FillEllipse(dotBrush, x, y + h - dotSize, dotSize, dotSize);
                x += 9f * scale;
                continue;
            }

            var active = character switch
            {
                '0' => "ab cdef".Replace(" ", ""),
                '1' => "bc",
                '2' => "abged",
                '3' => "abgcd",
                '4' => "fgbc",
                '5' => "afgcd",
                '6' => "afgecd",
                '7' => "abc",
                '8' => "abcdefg",
                '9' => "abfgcd",
                '-' => "g",
                _ => ""
            };

            DrawSegment(e.Graphics, 'a', active.Contains('a'), x + t, y, w - 2 * t, t);
            DrawSegment(e.Graphics, 'g', active.Contains('g'), x + t, y + h / 2 - t / 2, w - 2 * t, t);
            DrawSegment(e.Graphics, 'd', active.Contains('d'), x + t, y + h - t, w - 2 * t, t);
            DrawSegment(e.Graphics, 'f', active.Contains('f'), x, y + t, t, h / 2 - 1.5f * t);
            DrawSegment(e.Graphics, 'b', active.Contains('b'), x + w - t, y + t, t, h / 2 - 1.5f * t);
            DrawSegment(e.Graphics, 'e', active.Contains('e'), x, y + h / 2 + t / 2, t, h / 2 - 1.5f * t);
            DrawSegment(e.Graphics, 'c', active.Contains('c'), x + w - t, y + h / 2 + t / 2, t, h / 2 - 1.5f * t);
            x += w + spacing;
        }
    }

    private static void DrawSegment(Graphics graphics, char name, bool lit,
        float x, float y, float width, float height)
    {
        using var brush = new SolidBrush(lit ? LitColor : UnlitColor);
        graphics.FillRectangle(brush, x, y, Math.Max(1f, width), Math.Max(1f, height));
    }
}
