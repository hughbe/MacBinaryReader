using System.ComponentModel;
using MacBinaryReader;
using Spectre.Console;
using Spectre.Console.Cli;

var app = new CommandApp();
app.Configure(config =>
{
    config.SetApplicationName("macbinary-dumper");
    config.AddCommand<InfoCommand>("info").WithDescription("Show a MacBinary file's header.");
    config.AddCommand<ExtractCommand>("extract").WithDescription("Write a MacBinary file's forks to files.");
});

return app.Run(args);

sealed class InputSettings : CommandSettings
{
    [CommandArgument(0, "<input>")]
    [Description("The MacBinary file.")]
    public required string Input { get; init; }
}

sealed class ExtractSettings : CommandSettings
{
    [CommandArgument(0, "<input>")]
    [Description("The MacBinary file.")]
    public required string Input { get; init; }

    [CommandOption("-o|--output")]
    [Description("The folder to write to. Defaults to the current folder.")]
    public string? Output { get; init; }
}

static class Reader
{
    public static MacBinaryFile? Open(string path, out Stream? stream)
    {
        stream = null;
        if (!File.Exists(path))
        {
            AnsiConsole.MarkupLineInterpolated($"[red]File not found[/]: {path}");
            return null;
        }

        stream = File.OpenRead(path);
        try
        {
            return new MacBinaryFile(stream);
        }
        catch (ArgumentException ex)
        {
            AnsiConsole.MarkupLineInterpolated($"[red]Not a MacBinary file[/]: {ex.Message}");
            return null;
        }
    }
}

sealed class InfoCommand : Command<InputSettings>
{
    public override int Execute(CommandContext context, InputSettings settings, CancellationToken cancellationToken)
    {
        var file = Reader.Open(settings.Input, out var stream);
        using (stream)
        {
            if (file is null)
            {
                return 1;
            }

            var header = file.Header;
            var table = new Table().AddColumn("Field").AddColumn("Value");
            void Row(string name, object value) => table.AddRow(Markup.Escape(name), Markup.Escape(value.ToString() ?? ""));
            Row("Version", header.Version);
            Row("File name", header.FileName.ToString());
            Row("File type", header.FileType.ToString());
            Row("Creator", header.Creator.ToString());
            Row("Finder flags", $"0x{(ushort)header.FinderFlags:X4} ({header.FinderFlags})");
            Row("Label colour", header.FinderFlags.GetColor());
            Row("Icon position", $"({header.HorizontalPosition}, {header.VerticalPosition})");
            Row("Window or folder ID", header.WindowOrFolderId);
            Row("Protected", header.IsProtected);
            Row("Data fork", $"{header.DataForkLength} bytes at {file.DataForkOffset}");
            Row("Resource fork", $"{header.ResourceForkLength} bytes at {file.ResourceForkOffset}");
            Row("Created", header.CreationDate.ToDateTime());
            Row("Modified", header.ModificationDate.ToDateTime());
            Row("Comment length", header.CommentLength);
            Row("Signature", header.Signature.Value == 0 ? "(none)" : header.Signature.ToString());
            Row("Script", header.ScriptCode);
            Row("Extended Finder flags", $"0x{header.ExtendedFinderFlags:X2}");
            Row("Unpacked length", header.UnpackedLength);
            Row("Secondary header length", header.SecondaryHeaderLength);
            Row("Version written", header.VersionWritten);
            Row("Minimum version", header.MinimumVersion);
            Row("CRC", $"0x{header.Crc:X4} ({(header.IsCrcValid ? "valid" : "not valid")})");
            AnsiConsole.Write(table);

            string comment = file.GetComment();
            if (comment.Length > 0)
            {
                AnsiConsole.MarkupLineInterpolated($"[green]Comment[/]: {comment}");
            }

            return 0;
        }
    }
}

sealed class ExtractCommand : Command<ExtractSettings>
{
    public override int Execute(CommandContext context, ExtractSettings settings, CancellationToken cancellationToken)
    {
        var file = Reader.Open(settings.Input, out var stream);
        using (stream)
        {
            if (file is null)
            {
                return 1;
            }

            string folder = settings.Output ?? Directory.GetCurrentDirectory();
            Directory.CreateDirectory(folder);
            string name = file.Header.FileName.Length > 0
                ? SafeName(file.Header.FileName.ToString())
                : Path.GetFileNameWithoutExtension(settings.Input);

            string dataPath = Path.Combine(folder, name);
            using (var data = File.Create(dataPath))
            {
                file.GetDataFork(data);
            }

            AnsiConsole.MarkupLineInterpolated($"Wrote the data fork to {dataPath} ({file.Header.DataForkLength} bytes).");
            if (file.Header.ResourceForkLength > 0)
            {
                string resourcePath = dataPath + ".rsrc";
                using (var resource = File.Create(resourcePath))
                {
                    file.GetResourceFork(resource);
                }

                AnsiConsole.MarkupLineInterpolated($"Wrote the resource fork to {resourcePath} ({file.Header.ResourceForkLength} bytes).");
            }

            return 0;
        }
    }

    // Replaces characters no file system accepts, including ':' (the classic Mac OS separator) and '/'.
    private static string SafeName(string name)
    {
        var characters = name.ToCharArray();
        var invalid = Path.GetInvalidFileNameChars();
        for (int i = 0; i < characters.Length; i++)
        {
            if (Array.IndexOf(invalid, characters[i]) >= 0 || characters[i] is ':' or '/' or '\\' or '<' or '>' or '"' or '|' or '?' or '*')
            {
                characters[i] = '_';
            }
        }

        return new string(characters);
    }
}
