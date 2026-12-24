using Avalonia.Markup.Xaml;
using Avalonia.Styling;

namespace Palitra.App;

/// <summary>The shapes and sizes of the controls: square, flat and close together.</summary>
public sealed partial class Look : Styles
{
    public Look() => AvaloniaXamlLoader.Load(this);
}
