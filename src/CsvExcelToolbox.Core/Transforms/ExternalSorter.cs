namespace CsvExcelToolbox.Core.Transforms;

/// <summary>
/// A stable sort that keeps at most one part of the rows in memory: parts are sorted and written to temporary files,
/// then merged. Small tables are sorted in memory without temporary files.
/// </summary>
internal static class ExternalSorter
{
    public static IEnumerable<string[]> Sort(IEnumerable<string[]> rows, IComparer<string[]> comparer, StepContext context)
    {
        var chunk = new List<string[]>();
        long characters = 0;
        var files = new List<string>();
        try
        {
            foreach (var row in rows)
            {
                context.CancellationToken.ThrowIfCancellationRequested();
                chunk.Add(row);
                foreach (var cell in row)
                {
                    characters += cell.Length + 8;
                }
                if (chunk.Count >= context.SortChunkRows || characters >= context.SortChunkCharacters)
                {
                    files.Add(WriteChunk(SortStable(chunk, comparer), context));
                    chunk.Clear();
                    characters = 0;
                }
            }
            if (files.Count == 0)
            {
                foreach (var row in SortStable(chunk, comparer))
                {
                    yield return row;
                }
                yield break;
            }
            if (chunk.Count > 0)
            {
                files.Add(WriteChunk(SortStable(chunk, comparer), context));
                chunk.Clear();
            }
            foreach (var row in Merge(files, comparer, context))
            {
                yield return row;
            }
        }
        finally
        {
            foreach (var file in files)
            {
                try
                {
                    File.Delete(file);
                }
                catch (IOException)
                {
                    // A temporary file that cannot be deleted now is left to the system's clean-up.
                }
            }
        }
    }

    private static List<string[]> SortStable(List<string[]> rows, IComparer<string[]> comparer) => rows.OrderBy(r => r, comparer).ToList();

    private static string WriteChunk(List<string[]> rows, StepContext context)
    {
        var path = Path.Combine(context.TempFolder ?? Path.GetTempPath(), $"csv-excel-toolbox-sort-{Guid.NewGuid():N}.tmp");
        using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 64 * 1024);
        using var writer = new BinaryWriter(stream);
        foreach (var row in rows)
        {
            writer.Write(row.Length);
            foreach (var cell in row)
            {
                writer.Write(cell);
            }
        }
        return path;
    }

    private static IEnumerable<string[]> ReadChunk(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 64 * 1024);
        using var reader = new BinaryReader(stream);
        while (stream.Position < stream.Length)
        {
            var count = reader.ReadInt32();
            var row = new string[count];
            for (var i = 0; i < count; i++)
            {
                row[i] = reader.ReadString();
            }
            yield return row;
        }
    }

    private static IEnumerable<string[]> Merge(List<string> files, IComparer<string[]> comparer, StepContext context)
    {
        var readers = files.Select(f => ReadChunk(f).GetEnumerator()).ToList();
        try
        {
            // Equal rows come from the earlier part first, which keeps the sort stable.
            var queue = new PriorityQueue<int, (string[] Row, int Part)>(Comparer<(string[] Row, int Part)>.Create((a, b) =>
            {
                var c = comparer.Compare(a.Row, b.Row);
                return c != 0 ? c : a.Part.CompareTo(b.Part);
            }));
            for (var i = 0; i < readers.Count; i++)
            {
                if (readers[i].MoveNext())
                {
                    queue.Enqueue(i, (readers[i].Current, i));
                }
            }
            while (queue.TryDequeue(out var part, out var item))
            {
                context.CancellationToken.ThrowIfCancellationRequested();
                yield return item.Row;
                if (readers[part].MoveNext())
                {
                    queue.Enqueue(part, (readers[part].Current, part));
                }
            }
        }
        finally
        {
            foreach (var reader in readers)
            {
                reader.Dispose();
            }
        }
    }
}
