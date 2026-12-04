using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace SqlSource.Repository;

// The role of an image in the tests: the default runs every test and is the one things are recorded on, the floor is
// the oldest supported server, which CI runs too, and an image between them is a supported line the nightly run runs.
public enum PinnedImageRole
{
    Default,
    Floor,
    Between,
}

// A line of the registry: the engine by its name in tools/test-scopes.txt, the image's role, the image, and the version
// its server reports, one word, whole.
public sealed record PinnedImage(string Engine, PinnedImageRole Role, string Image, string Version);

// tests/DatabaseTests/TestHarness/pinned-images.txt, the one registry of the images the tests run, read the same way as
// tools/pinned-images.sh reads it.  Its head comment gives the grammar.  It lives here, beside TestScopes, because the
// harness and tests/SqlSource.Repository.Tests both reference this project, and the second references no harness.
public sealed class PinnedImages
{
    private static readonly Lazy<PinnedImages> RepositoryFile = new(() =>
        Parse(File.ReadAllText(RepositoryRoot.Path("tests", "DatabaseTests", "TestHarness", "pinned-images.txt")))
    );

    private readonly List<PinnedImage> _images = [];
    private readonly List<string> _engines = [];
    private readonly List<string> _packages = [];

    private PinnedImages() { }

    public static PinnedImages Repository => RepositoryFile.Value;

    // The engines, in the order of their first lines.
    public IReadOnlyList<string> Engines => _engines;

    // Every image, in the order of its line.
    public IReadOnlyList<PinnedImage> All => _images;

    public string PostgisPackage => _packages[0];

    // The images of an engine, in the order of their lines; none for an engine the registry lacks.
    public IReadOnlyList<PinnedImage> Of(string engine) =>
        [.. _images.Where(image => string.Equals(image.Engine, engine, StringComparison.Ordinal))];

    public static PinnedImages Parse(string text)
    {
        var registry = new PinnedImages();
        var lines = text.Split('\n');
        for (var index = 0; index < lines.Length; index++)
        {
            var line = lines[index].Trim();
            if (line.Length == 0 || line[0] == '#')
            {
                continue;
            }

            var words = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            switch (words[0])
            {
                case "image":
                    registry.AddImage(words, index + 1);
                    break;
                case "postgis":
                    registry.AddPackage(words, index + 1);
                    break;
                default:
                    throw Refused(index + 1, $"'{words[0]}' begins no line; a line is 'image' or 'postgis'.");
            }
        }

        registry.CheckWhole();
        return registry;
    }

    private static FormatException Refused(int lineNumber, string reason) =>
        new($"Pinned images line {lineNumber}: {reason}");

    private void AddImage(string[] words, int lineNumber)
    {
        if (words.Length != 5)
        {
            throw Refused(lineNumber, "expected 'image <engine> <role> <image> <version>', the version one word.");
        }

        var role = words[2] switch
        {
            "default" => PinnedImageRole.Default,
            "floor" => PinnedImageRole.Floor,
            "between" => PinnedImageRole.Between,
            _ => throw Refused(lineNumber, $"'{words[2]}' is no role; a role is default, floor or between."),
        };

        if (_images.Any(image => string.Equals(image.Image, words[3], StringComparison.Ordinal)))
        {
            throw Refused(lineNumber, $"the image '{words[3]}' is already named.");
        }

        if (!_engines.Contains(words[1], StringComparer.Ordinal))
        {
            _engines.Add(words[1]);
        }

        _images.Add(new PinnedImage(words[1], role, words[3], words[4]));
    }

    private void AddPackage(string[] words, int lineNumber)
    {
        if (words.Length != 2)
        {
            throw Refused(lineNumber, "expected 'postgis <package>'.");
        }

        _packages.Add(words[1]);
    }

    private void CheckWhole()
    {
        foreach (var engine in _engines)
        {
            foreach (
                var (role, word) in new[] { (PinnedImageRole.Default, "default"), (PinnedImageRole.Floor, "floor") }
            )
            {
                var count = _images.Count(image =>
                    image.Role == role && string.Equals(image.Engine, engine, StringComparison.Ordinal)
                );
                if (count != 1)
                {
                    throw new FormatException(
                        $"Pinned images: the engine '{engine}' has {count} {word} " + "images, and needs exactly one."
                    );
                }
            }
        }

        if (_packages.Count != 1)
        {
            throw new FormatException(
                $"Pinned images: {_packages.Count} postgis lines, and the file needs exactly one."
            );
        }
    }
}
