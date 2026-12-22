namespace Palitra.IO;

/// <summary>A file cannot be read or written as an image. The message is meant for the user.</summary>
public sealed class ImageFormatException(string message, Exception? inner = null) : Exception(message, inner);
