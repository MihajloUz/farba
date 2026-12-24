# Farba

Farba is a free, open-source image editor for Linux that looks and works like Paint.NET. Use it to edit photos or to draw. The name means "paint" in Ukrainian.

- **Tools:** paintbrush, pencil, eraser, fill, gradient, text, shapes, clone stamp, recolor, selections and magic wand
- **Layers** with opacity and blend modes
- **Adjustments:** levels, curves, hue and saturation, sepia and more
- **Effects:** blurs, sharpen, noise, glow, drop shadow and more
- **Files:** PNG, JPEG, BMP, WebP, and `.farba`, which keeps your layers

Farba can't open Paint.NET's `.pdn` files yet. It is built with C# and Avalonia, which also run on Windows and macOS, but Farba has not been tested there.

## Run it

There is no installer yet. Install the .NET 10 SDK or newer. With a newer one, also install the .NET 10 runtime. Then run this in the project folder:

```sh
dotnet run --project src/Farba.App
```

To open a picture right away:

```sh
dotnet run --project src/Farba.App -- picture.png
```

## License

[MIT](LICENSE)

Farba is an independent project and is not affiliated with Paint.NET. The code and icons are its own.
