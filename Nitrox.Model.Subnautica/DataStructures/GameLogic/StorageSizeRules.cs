using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace Nitrox.Model.Subnautica.DataStructures.GameLogic;

/// <summary>
/// The large storage (docs/coop/LARGE_STORAGE.md): the player's inventory, the lockers, the Carry-All, the Waterproof Locker, the escape pod locker, the Cyclops lockers, the Seamoth storage modules and the
/// Prawn Suit storage all get one bigger grid (7 wide and 30 high unless the server's options, or in single player <c>storage.cfg</c>, say otherwise), and a grid higher than <see cref="VISIBLE_ROWS" /> rows scrolls in the PDA. Free of game types so
/// that the numbers, the file and the scroll arithmetic are tested.
/// </summary>
public static class StorageSizeRules
{
    public const int DEFAULT_WIDTH = 7;
    public const int DEFAULT_HEIGHT = 30;

    /// <summary>The PDA has room for this many rows (the game's own largest grid, the player's inventory, is eight high); a higher grid scrolls.</summary>
    public const int VISIBLE_ROWS = 8;

    public const int MIN_WIDTH = 1;

    /// <summary>The two grids of the PDA's inventory page sit side by side: wider than eight columns they run into each other.</summary>
    public const int MAX_WIDTH = 8;

    public const int MIN_HEIGHT = 1;
    public const int MAX_HEIGHT = 100;

    public const string FILE_NAME = "storage.cfg";

    public const string DEFAULT_FILE_TEXT = """
        # MultiNaughtica large storage (docs/coop/LARGE_STORAGE.md)
        # The size of the player's inventory, the lockers, the Carry-All, the Waterproof Locker, the escape pod locker,
        # the Cyclops lockers, the Seamoth storage modules and the Prawn Suit storage.
        # This file is used in single player only: on a server every player gets the size of the server (StorageWidth and StorageHeight in its server.cfg).
        # Width: 1 to 8 columns. Height: 1 to 100 rows (more than 8 rows scroll with the mouse wheel or the scrollbar).
        # Changes take effect the next time the game starts.
        Width=7
        Height=30

        """;

    /// <summary>Reads <c>Width=</c> and <c>Height=</c> from the text of <c>storage.cfg</c>. A missing, unreadable or out-of-range value keeps its default (out of range is clamped); every problem is reported.</summary>
    public static (int Width, int Height) Parse(string? text, ICollection<string>? messages = null)
    {
        int width = DEFAULT_WIDTH;
        int height = DEFAULT_HEIGHT;
        if (string.IsNullOrEmpty(text))
        {
            return (width, height);
        }

        using StringReader reader = new(text);
        while (reader.ReadLine() is { } rawLine)
        {
            string line = rawLine.Trim();
            if (line.Length == 0 || line[0] == '#' || line[0] == ';')
            {
                continue;
            }
            int separator = line.IndexOf('=');
            if (separator <= 0)
            {
                messages?.Add($"Ignored the line '{line}': expected Name=Value");
                continue;
            }
            string key = line.Substring(0, separator).Trim();
            string value = line.Substring(separator + 1).Trim();
            if (key.Equals("Width", StringComparison.OrdinalIgnoreCase))
            {
                width = ReadNumber(key, value, MIN_WIDTH, MAX_WIDTH, DEFAULT_WIDTH, messages);
            }
            else if (key.Equals("Height", StringComparison.OrdinalIgnoreCase))
            {
                height = ReadNumber(key, value, MIN_HEIGHT, MAX_HEIGHT, DEFAULT_HEIGHT, messages);
            }
            else
            {
                messages?.Add($"Ignored the unknown setting '{key}'");
            }
        }
        return (width, height);
    }

    /// <summary>
    /// Keeps a size from the server's options (<c>StorageWidth</c>, <c>StorageHeight</c>) or from the join data inside the limits: a number outside is clamped to the nearest limit and reported.
    /// </summary>
    public static (int Width, int Height) Clamp(int width, int height, ICollection<string>? messages = null)
    {
        return (ClampNumber("StorageWidth", width, MIN_WIDTH, MAX_WIDTH, messages), ClampNumber("StorageHeight", height, MIN_HEIGHT, MAX_HEIGHT, messages));
    }

    private static int ClampNumber(string key, int number, int min, int max, ICollection<string>? messages)
    {
        if (number >= min && number <= max)
        {
            return number;
        }
        int clamped = Math.Max(min, Math.Min(max, number));
        messages?.Add($"{key}={number} is outside {min} to {max}, using {clamped}");
        return clamped;
    }

    private static int ReadNumber(string key, string value, int min, int max, int fallback, ICollection<string>? messages)
    {
        if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int number))
        {
            messages?.Add($"{key}={value} is not a whole number, using {fallback}");
            return fallback;
        }
        return ClampNumber(key, number, min, max, messages);
    }

    /// <summary>How many rows of a grid <paramref name="height" /> rows high the PDA shows at once.</summary>
    public static int VisibleRows(int height) => Math.Max(0, Math.Min(height, VISIBLE_ROWS));

    /// <summary>The highest first visible row: 0 when the whole grid fits.</summary>
    public static int MaxTopRow(int height) => Math.Max(0, height - VisibleRows(height));

    /// <summary>Keeps the first visible row inside the grid.</summary>
    public static int ClampTopRow(int topRow, int height) => Math.Max(0, Math.Min(MaxTopRow(height), topRow));

    /// <summary>One notch of the mouse wheel moves one row: up (a positive delta) shows earlier rows, down shows later ones.</summary>
    public static int ScrollByWheel(int topRow, float wheelDelta, int height)
    {
        int step = wheelDelta > 0 ? -1 : wheelDelta < 0 ? 1 : 0;
        return ClampTopRow(topRow + step, height);
    }

    /// <summary>The position of a top-to-bottom scrollbar (0 at the top, 1 at the bottom) for the first visible row.</summary>
    public static float ScrollbarValue(int topRow, int height)
    {
        int max = MaxTopRow(height);
        return max == 0 ? 0f : (float)ClampTopRow(topRow, height) / max;
    }

    /// <summary>The first visible row for a position of the scrollbar, snapped to whole rows.</summary>
    public static int TopRowFromScrollbar(float value, int height)
    {
        int max = MaxTopRow(height);
        if (float.IsNaN(value))
        {
            return 0;
        }
        return ClampTopRow((int)Math.Round(Math.Max(0f, Math.Min(1f, value)) * max, MidpointRounding.AwayFromZero), height);
    }

    /// <summary>The length of the scrollbar's handle as a fraction of the bar: the visible part of the grid.</summary>
    public static float ScrollbarSize(int height) => height <= 0 ? 1f : (float)VisibleRows(height) / height;
}
