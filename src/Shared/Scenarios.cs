using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace Bench;

/// <summary>A view and one change to it. Only WPF's public API, so all stacks run the same code.</summary>
internal abstract class Scenario
{
    public abstract FrameworkElement Build();

    /// <summary>Changes the view so that exactly one new frame is needed.</summary>
    public abstract void Step(int step);

    public static Scenario Create(string name) => name switch
    {
        "editor-type" => new EditorScenario(EditorAction.Type),
        "editor-caret" => new EditorScenario(EditorAction.Caret),
        "editor-scroll" => new EditorScenario(EditorAction.Scroll),
        "form-hover" => new FormScenario(),
        "grid-scroll" => new GridScenario(),
        "shapes" => new ShapesScenario(),
        "fullwindow" => new FullWindowScenario(),
        "effects" => new EffectsScenario(),
        "idle" => new EditorScenario(EditorAction.None),
        _ => throw new ArgumentException("Unknown scenario " + name),
    };
}

internal enum EditorAction
{
    None,
    Type,
    Caret,
    Scroll,
}

/// <summary>
/// What a code editor does: a visual per text line, coloured words. Typing draws one line again, the caret toggles one
/// small rectangle, scrolling moves every line by one and draws the line that came into view.
/// </summary>
internal sealed class EditorScenario(EditorAction action) : Scenario
{
    private CodeView? _view;

    public override FrameworkElement Build() => _view = new CodeView();

    public override void Step(int step)
    {
        switch (action)
        {
            case EditorAction.Type:
                _view!.Type(step);
                break;
            case EditorAction.Caret:
                _view!.ToggleCaret();
                break;
            case EditorAction.Scroll:
                _view!.ScrollOneLine();
                break;
        }
    }

    private sealed class CodeView : FrameworkElement
    {
        private const double LineHeight = 18;
        private static readonly Typeface Mono = new(OperatingSystem.IsWindows() ? "Consolas" : "DejaVu Sans Mono");
        private static readonly Brush[] Colors = { Brushes.Blue, Brushes.Black, Brushes.DarkGreen, Brushes.Black, Brushes.Brown, Brushes.Teal };
        private static readonly string[] Vocabulary =
            "public static void return string value await Task context builder.Append(item) if (index >= count) { } var result = new List<string>(); // comment foreach".Split(' ');

        private readonly VisualCollection _children;
        private readonly List<DrawingVisual> _lines = new();
        private readonly DrawingVisual _caret = new();
        private int _firstLine;
        private bool _caretOn = true;
        private string _typed = "";

        public CodeView()
        {
            _children = new VisualCollection(this);
            ClipToBounds = true;
        }

        protected override int VisualChildrenCount => _children.Count;

        protected override Visual GetVisualChild(int index) => _children[index];

        protected override Size ArrangeOverride(Size finalSize)
        {
            int count = (int)Math.Ceiling(finalSize.Height / LineHeight);
            if (count != _lines.Count)
            {
                _children.Clear();
                _lines.Clear();
                for (int i = 0; i < count; i++)
                {
                    var line = new DrawingVisual();
                    DrawLine(line, i, "");
                    line.Offset = new Vector(0, i * LineHeight);
                    _lines.Add(line);
                    _children.Add(line);
                }

                DrawCaret();
                _children.Add(_caret);
            }

            return finalSize;
        }

        protected override void OnRender(DrawingContext drawingContext) =>
            drawingContext.DrawRectangle(Brushes.White, null, new Rect(RenderSize));

        public void Type(int step)
        {
            _typed = step % 40 == 0 ? "" : _typed + (char)('a' + (step % 26));
            DrawLine(_lines[_lines.Count / 2], _lines.Count / 2, _typed);
        }

        public void ToggleCaret()
        {
            _caretOn = !_caretOn;
            DrawCaret();
        }

        public void ScrollOneLine()
        {
            _firstLine++;
            DrawingVisual reused = _lines[0];
            _lines.RemoveAt(0);
            _lines.Add(reused);
            DrawLine(reused, _firstLine + _lines.Count - 1, "");
            for (int i = 0; i < _lines.Count; i++)
            {
                _lines[i].Offset = new Vector(0, i * LineHeight);
            }
        }

        private void DrawCaret()
        {
            using DrawingContext context = _caret.RenderOpen();
            if (_caretOn)
            {
                context.DrawRectangle(Brushes.Black, null, new Rect(200, 10 * LineHeight, 2, LineHeight));
            }
        }

        private static void DrawLine(DrawingVisual visual, int number, string suffix)
        {
            using DrawingContext context = visual.RenderOpen();
            Text(context, (number + 1).ToString(CultureInfo.InvariantCulture), 8, Brushes.SteelBlue);
            double x = 64 + (number % 4 * 24);
            for (int word = 0; word < 9; word++)
            {
                x += Text(context, Vocabulary[((number * 7) + (word * 5)) % Vocabulary.Length] + " ", x, Colors[(number + word) % Colors.Length]);
            }

            if (suffix.Length > 0)
            {
                Text(context, suffix, x, Brushes.Black);
            }
        }

        private static double Text(DrawingContext context, string text, double x, Brush brush)
        {
            var formatted = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Mono, 13, brush, 1.0);
            context.DrawText(formatted, new Point(x, 1));
            return formatted.WidthIncludingTrailingWhitespace;
        }
    }
}

/// <summary>A form of 120 ordinary controls; the background of one button changes.</summary>
internal sealed class FormScenario : Scenario
{
    private readonly List<Button> _buttons = new();

    public override FrameworkElement Build()
    {
        var grid = new UniformGrid { Columns = 6, Margin = new Thickness(16) };
        for (int i = 0; i < 120; i++)
        {
            FrameworkElement control = (i % 4) switch
            {
                0 => new Button { Content = "Button " + i },
                1 => new TextBox { Text = "Value " + i },
                2 => new CheckBox { Content = "Option " + i, IsChecked = i % 3 == 0 },
                _ => new ComboBox { ItemsSource = new[] { "One", "Two", "Three" }, SelectedIndex = i % 3 },
            };
            control.Margin = new Thickness(6);
            control.VerticalAlignment = VerticalAlignment.Center;
            if (control is Button button)
            {
                _buttons.Add(button);
            }

            grid.Children.Add(control);
        }

        return grid;
    }

    public override void Step(int step)
    {
        Button button = _buttons[step / 2 % _buttons.Count];
        button.Background = step % 2 == 0 ? Brushes.LightSkyBlue : Brushes.LightGray;
    }
}

/// <summary>A virtualized DataGrid of 10,000 rows, scrolled one row.</summary>
internal sealed class GridScenario : Scenario
{
    private DataGrid? _grid;
    private ScrollViewer? _viewer;

    public override FrameworkElement Build()
    {
        _grid = new DataGrid
        {
            ItemsSource = Enumerable.Range(1, 10000).Select(i => new Row(i, "Customer " + (i * 37 % 1000), "City " + (i % 40), i * 7919 % 100000 / 7.0, i % 3 == 0)).ToList(),
            AutoGenerateColumns = false,
            IsReadOnly = true,
        };
        _grid.Columns.Add(new DataGridTextColumn { Header = "Id", Binding = new Binding(nameof(Row.Id)), Width = 80 });
        _grid.Columns.Add(new DataGridTextColumn { Header = "Customer", Binding = new Binding(nameof(Row.Customer)), Width = 260 });
        _grid.Columns.Add(new DataGridTextColumn { Header = "City", Binding = new Binding(nameof(Row.City)), Width = 200 });
        _grid.Columns.Add(new DataGridTextColumn { Header = "Amount", Binding = new Binding(nameof(Row.Amount)) { StringFormat = "N2" }, Width = 160 });
        _grid.Columns.Add(new DataGridCheckBoxColumn { Header = "Paid", Binding = new Binding(nameof(Row.Paid)) { Mode = BindingMode.OneWay }, Width = 80 });
        return _grid;
    }

    public override void Step(int step)
    {
        _viewer ??= Find(_grid!) ?? throw new InvalidOperationException("The DataGrid has no ScrollViewer.");
        _viewer.ScrollToVerticalOffset(step + 1);
    }

    private static ScrollViewer? Find(DependencyObject root)
    {
        if (root is ScrollViewer viewer)
        {
            return viewer;
        }

        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            if (Find(VisualTreeHelper.GetChild(root, i)) is { } found)
            {
                return found;
            }
        }

        return null;
    }

    public sealed record Row(int Id, string Customer, string City, double Amount, bool Paid);
}

/// <summary>48 stroked shapes with gradient fills, all rotated.</summary>
internal sealed class ShapesScenario : Scenario
{
    private readonly List<RotateTransform> _rotations = new();

    public override FrameworkElement Build()
    {
        var grid = new UniformGrid { Columns = 8, Rows = 6 };
        for (int i = 0; i < 48; i++)
        {
            var rotation = new RotateTransform();
            Shape shape = i % 2 == 0 ? new Rectangle { Width = 100, Height = 60, RadiusX = 8, RadiusY = 8 } : new Ellipse { Width = 100, Height = 70 };
            shape.Fill = new LinearGradientBrush(Color.FromRgb((byte)(40 * (i % 6)), 120, 200), Color.FromRgb(250, (byte)(20 * (i % 12)), 90), 45);
            shape.Stroke = Brushes.Black;
            shape.StrokeThickness = 1.5;
            shape.RenderTransformOrigin = new Point(0.5, 0.5);
            shape.RenderTransform = rotation;
            _rotations.Add(rotation);
            grid.Children.Add(shape);
        }

        return grid;
    }

    public override void Step(int step)
    {
        for (int i = 0; i < _rotations.Count; i++)
        {
            _rotations[i].Angle = (step * (1 + (i % 5))) % 360;
        }
    }
}

/// <summary>Every pixel changes: eight translucent gradient layers as large as the window, their gradients moved.</summary>
internal sealed class FullWindowScenario : Scenario
{
    private readonly List<LinearGradientBrush> _brushes = new();

    public override FrameworkElement Build()
    {
        var grid = new Grid { Background = Brushes.White };
        for (int i = 0; i < 8; i++)
        {
            var brush = new LinearGradientBrush(Color.FromArgb(90, (byte)(i * 30), 80, 200), Color.FromArgb(90, 240, (byte)(i * 25), 60), new Point(0, 0), new Point(1, 1));
            _brushes.Add(brush);
            grid.Children.Add(new Rectangle { Fill = brush });
        }

        return grid;
    }

    public override void Step(int step)
    {
        for (int i = 0; i < _brushes.Count; i++)
        {
            _brushes[i].EndPoint = new Point(0.3 + (((step + (i * 9)) % 70) / 100.0), 1);
        }
    }
}

/// <summary>12 cards with a drop shadow and 4 blurred discs, all moved.</summary>
internal sealed class EffectsScenario : Scenario
{
    private readonly List<TranslateTransform> _moves = new();

    public override FrameworkElement Build()
    {
        var grid = new UniformGrid { Columns = 4, Rows = 4, Background = Brushes.WhiteSmoke };
        for (int i = 0; i < 16; i++)
        {
            var move = new TranslateTransform();
            _moves.Add(move);
            FrameworkElement element = i % 4 == 3
                ? new Ellipse { Width = 110, Height = 110, Fill = Brushes.Orange, Effect = new BlurEffect { Radius = 16 } }
                : new Border
                {
                    Width = 200,
                    Height = 110,
                    CornerRadius = new CornerRadius(8),
                    Background = Brushes.White,
                    Effect = new DropShadowEffect { BlurRadius = 18, ShadowDepth = 4, Opacity = 0.4 },
                    Child = new TextBlock { Text = "Card " + i, Margin = new Thickness(12) },
                };
            element.RenderTransform = move;
            grid.Children.Add(element);
        }

        return grid;
    }

    public override void Step(int step)
    {
        for (int i = 0; i < _moves.Count; i++)
        {
            _moves[i].X = (step + i) % 24;
        }
    }
}
