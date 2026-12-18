namespace FinishImageExporter.Core.Lynx;

/// <summary>
/// Reads the <c>.lif</c> files of a folder (not of its subfolders) again and again, for example once every two seconds.
/// It reads a file only when the file has settled, and reads it again only when it changes.
/// </summary>
/// <param name="directory">The FinishLynx event directory. It can be on a network drive.</param>
/// <param name="settle">How long a file must stay unchanged before it is read. Reason: FinishLynx can still be writing it.</param>
/// <param name="reread">
/// How often a file is read again, also if its size and file time did not change.
/// Reason: cheap insurance against a program that keeps the old file time, or a network drive that gives old file details.
/// </param>
public sealed class LifFolderScanner(string directory, TimeSpan settle, TimeSpan reread)
{
    private readonly Dictionary<string, Entry> _files = [];

    // The app calls Settled on its thread, while a scan can run on another thread.
    private readonly Lock _settledLock = new();
    private readonly HashSet<string> _settled = [];

    public string Directory { get; } = directory;

    /// <summary>Tells that the app wrote a file completely, so the next scan reads it without waiting for the settle time.</summary>
    /// <param name="fileName">The file name in the folder, for example <c>10C-1-01.lif</c>.</param>
    public void Settled(string fileName)
    {
        lock (_settledLock)
        {
            _settled.Add(fileName);
        }
    }

    /// <summary>
    /// The races of the folder in race number order.
    /// A file is read when its size and write time have not changed for the settle time on this computer's clock
    /// (the clock of a network drive can be different), or, the first time it is seen, when its write time is at least the settle time ago.
    /// A settled file is also read again when it was last read the reread time ago; if its contents did not change, its race stays the same object.
    /// A file that cannot be read keeps its last results and is read again in the next scan.
    /// </summary>
    /// <param name="nowUtc">The time now on this computer.</param>
    /// <exception cref="IOException">The folder cannot be read, for example because it does not exist.</exception>
    public IReadOnlyList<LifRace> Scan(DateTime nowUtc)
    {
        var seen = new HashSet<string>();
        foreach (var file in new DirectoryInfo(Directory).EnumerateFiles("*.lif"))
        {
            seen.Add(file.FullName);
            var signature = (file.Length, file.LastWriteTimeUtc);
            if (!_files.TryGetValue(file.FullName, out var entry))
            {
                var writtenAgo = nowUtc - signature.LastWriteTimeUtc;
                entry = new Entry { Signature = signature, UnchangedSince = writtenAgo >= settle ? nowUtc - writtenAgo : nowUtc };
                _files[file.FullName] = entry;
            }
            else if (entry.Signature != signature)
            {
                entry.Signature = signature;
                entry.UnchangedSince = nowUtc;
            }

            lock (_settledLock)
            {
                if (_settled.Remove(file.Name))
                {
                    entry.UnchangedSince = nowUtc - settle;
                }
            }

            var settled = nowUtc - entry.UnchangedSince >= settle;
            if (settled && (entry.ReadSignature != signature || nowUtc - entry.ReadAt >= reread))
            {
                try
                {
                    var bytes = File.ReadAllBytes(file.FullName);
                    if (entry.Bytes is null || !bytes.AsSpan().SequenceEqual(entry.Bytes))
                    {
                        // Only a change makes a new race. Reason: the view shows a race again only when it is another race.
                        entry.Race = LifFile.Parse(file.Name, LifFile.Decode(bytes).Text) with { WriteTimeUtc = signature.LastWriteTimeUtc };
                        entry.Bytes = bytes;
                    }

                    entry.ReadSignature = signature;
                    entry.ReadAt = nowUtc;
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    // FinishLynx can still have the file open. The next scan reads it again.
                }
            }
        }

        foreach (var gone in _files.Keys.Where(path => !seen.Contains(path)).ToList())
        {
            _files.Remove(gone);
        }

        return LifFile.InRaceOrder(_files.Values.Select(entry => entry.Race).OfType<LifRace>());
    }

    private sealed class Entry
    {
        public (long Length, DateTime LastWriteTimeUtc) Signature { get; set; }

        /// <summary>When this computer first saw the file with its current signature.</summary>
        public DateTime UnchangedSince { get; set; }

        /// <summary>The signature of the file when it was last read, or default if it was not read.</summary>
        public (long Length, DateTime LastWriteTimeUtc) ReadSignature { get; set; }

        /// <summary>When this computer last read the file.</summary>
        public DateTime ReadAt { get; set; }

        /// <summary>The contents of the file when it was last read, or null if it was not read.</summary>
        public byte[]? Bytes { get; set; }

        public LifRace? Race { get; set; }
    }
}
