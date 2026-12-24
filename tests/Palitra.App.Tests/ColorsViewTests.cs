using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Palitra.App;
using Palitra.Core;
using Xunit;

namespace Palitra.App.Tests;

public class ColorsViewTests
{
    private sealed class Shown
    {
        public ToolContext Context { get; } = new(new Document(1, 1));
        public ColorsView View { get; }
        public Window Window { get; }
        public int Changes { get; private set; }

        public Shown(string? folder = null)
        {
            View = new ColorsView(Context, folder)
            {
                HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left,
                VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top,
            };
            Window = new Window { Content = View, Width = 500, Height = 400 };
            Window.Show();
            Context.ColorsChanged += () => Changes++;
            Dispatcher.UIThread.RunJobs();
        }

        public void Click(double x, double y, MouseButton button = MouseButton.Left)
        {
            Window.MouseDown(new Point(x, y), button);
            Window.MouseUp(new Point(x, y), button);
            Dispatcher.UIThread.RunJobs();
        }

        public T Part<T>(string name) where T : Control =>
            View.GetVisualDescendants().OfType<T>().Single(c => c.Name == name);

        public void Press(string name, MouseButton button = MouseButton.Left)
        {
            var part = Part<Control>(name);
            var at = part.TranslatePoint(new Point(part.Bounds.Width / 2, part.Bounds.Height / 2), Window)!.Value;
            Click(at.X, at.Y, button);
        }

        public TextBox Box(string name) => Part<TextBox>(name);

        public void Type(string name, string text)
        {
            Box(name).Focus();
            Box(name).Text = text;
            Dispatcher.UIThread.RunJobs();
        }

        /// <summary>The middle of a palette cell.</summary>
        public void Cell(int column, int row, MouseButton button = MouseButton.Left) =>
            Click(8 + column * 12 + 6, 192 + row * 12 + 6, button);
    }

    private static readonly Bgra Black = new(0, 0, 0, 255), White = new(255, 255, 255, 255), Red = new(0, 0, 255, 255);

    [Fact]
    public Task MoreAndLessChangeTheSize() => Ui.Run(() =>
    {
        var shown = new Shown();
        Assert.Equal(new Size(208, 222), shown.View.Bounds.Size);
        shown.Press("more");
        Assert.Equal(new Size(386, 272), shown.View.Bounds.Size);
        shown.Press("more");
        Assert.Equal(new Size(208, 222), shown.View.Bounds.Size);
    });

    [Fact]
    public Task TheWheelSetsPrimaryWithTheLeftButtonAndSecondaryWithTheRight() => Ui.Run(() =>
    {
        var shown = new Shown();
        shown.Click(198, 112);
        Assert.Equal(Red, shown.Context.Primary);
        Assert.Equal(1, shown.Changes);
        shown.Click(128, 112, MouseButton.Right);
        Assert.Equal(White, shown.Context.Secondary);
    });

    [Fact]
    public Task ChoosingTheSecondarySquareSwapsTheButtons() => Ui.Run(() =>
    {
        var shown = new Shown();
        shown.Click(50, 55);
        shown.Click(198, 112);
        Assert.Equal(Red, shown.Context.Secondary);
        Assert.Equal(Black, shown.Context.Primary);
    });

    [Fact]
    public Task SwapAndReset() => Ui.Run(() =>
    {
        var shown = new Shown();
        shown.Press("swap");
        Assert.Equal(White, shown.Context.Primary);
        shown.Cell(2, 0);
        shown.Press("reset");
        Assert.Equal(Black, shown.Context.Primary);
        Assert.Equal(White, shown.Context.Secondary);
    });

    [Fact]
    public Task APaletteCellSetsAColor() => Ui.Run(() =>
    {
        var shown = new Shown();
        shown.Cell(2, 0);
        shown.Cell(0, 0, MouseButton.Right);
        Assert.Equal(Red, shown.Context.Primary);
        Assert.Equal(Black, shown.Context.Secondary);
    });

    [Fact]
    public Task AddStoresTheColorInTheNextCellAndKeepsIt() => Ui.Run(() =>
    {
        var folder = Directory.CreateTempSubdirectory().FullName;
        try
        {
            var shown = new Shown(folder);
            shown.Context.Primary = new Bgra(1, 2, 3, 255);
            shown.Press("add");
            shown.Cell(4, 1);
            Assert.Equal(new Bgra(1, 2, 3, 255), shown.Context.Primary);

            var again = new Shown(folder);
            again.Cell(4, 1);
            Assert.Equal(new Bgra(1, 2, 3, 255), again.Context.Primary);

            again.View.ResetPalette();
            again.Cell(4, 1);
            Assert.Equal(ColorPalette.Default()[20], again.Context.Primary);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    });

    [Fact]
    public Task PalettesAreSavedAndOpened() => Ui.Run(() =>
    {
        var folder = Directory.CreateTempSubdirectory().FullName;
        try
        {
            var path = Path.Combine(folder, "mine.txt");
            var shown = new Shown();
            var errors = new List<string>();
            shown.View.Failed += errors.Add;
            shown.View.PickSave = () => Task.FromResult<string?>(path);
            shown.View.PickOpen = () => Task.FromResult<string?>(path);

            shown.View.SavePalette().GetAwaiter().GetResult();
            Assert.Equal(ColorPalette.Default(), ColorPalette.Parse(File.ReadAllText(path)));

            File.WriteAllText(path, "FF010203\n");
            shown.View.OpenPalette().GetAwaiter().GetResult();
            shown.Cell(0, 0);
            Assert.Equal(new Bgra(3, 2, 1, 255), shown.Context.Primary);

            File.WriteAllText(path, "not a palette");
            shown.View.OpenPalette().GetAwaiter().GetResult();
            Assert.Single(errors);
            shown.Cell(1, 0);
            Assert.Equal(White, shown.Context.Primary);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    });

    [Fact]
    public Task TheBoxesFollowAndSetTheColor() => Ui.Run(() =>
    {
        var shown = new Shown();
        shown.Press("more");
        shown.Context.Primary = new Bgra(30, 20, 10, 255);
        Assert.Equal("10", shown.Box("R").Text);
        Assert.Equal("0A141E", shown.Box("Hex").Text);

        shown.Type("G", "200");
        Assert.Equal(new Bgra(30, 200, 10, 255), shown.Context.Primary);
        shown.Type("Hex", "FF0000");
        Assert.Equal(Red, shown.Context.Primary);
        Assert.Equal("100", shown.Box("S").Text);
        shown.Type("A", "128");
        Assert.Equal(128, shown.Context.Primary.A);
        shown.Type("A", "");
        Assert.Equal(128, shown.Context.Primary.A);
    });

    [Fact]
    public Task TheHueStaysWhileTheColorIsGray() => Ui.Run(() =>
    {
        var shown = new Shown();
        shown.Press("more");
        shown.Type("V", "100");
        shown.Type("H", "200");
        Assert.Equal(White, shown.Context.Primary);
        Assert.Equal("200", shown.Box("H").Text);
        shown.Type("S", "100");
        Assert.Equal(new Bgra(255, 170, 0, 255), shown.Context.Primary);
        shown.Type("V", "0");
        Assert.Equal("200", shown.Box("H").Text);
        Assert.Equal("100", shown.Box("S").Text);
    });

    [Fact]
    public Task AGradientBarSetsItsValueWhereItIsClicked() => Ui.Run(() =>
    {
        var shown = new Shown();
        shown.Press("more");
        shown.Press("barA");
        Assert.InRange(shown.Context.Primary.A, 124, 132);
    });

    [Fact]
    public Task ArrowsStepTheValue() => Ui.Run(() =>
    {
        var shown = new Shown();
        shown.Press("more");
        shown.Press("Rup");
        shown.Press("Rup");
        shown.Press("Rdown");
        Assert.Equal(1, shown.Context.Primary.R);
    });
}
