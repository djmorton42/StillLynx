using FinishImageExporter.Core.Lynx;

namespace FinishImageExporter.Tests.Lynx;

public class LifFolderScannerTests : IDisposable
{
    private static readonly TimeSpan Settle = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan Reread = TimeSpan.FromMinutes(1);
    private readonly TempFolder _folder = new();
    private DateTime _now = new(2026, 12, 1, 20, 0, 0, DateTimeKind.Utc);

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void A_file_written_before_the_settle_time_is_read_at_once()
    {
        Write("01A-1-01.lif", "1A", writtenSecondsAgo: 2);
        var scanner = NewScanner();

        Assert.Equal(["1A"], scanner.Scan(_now).Select(race => race.RaceNumber));
    }

    [Fact]
    public void A_race_has_the_write_time_of_its_file_when_it_was_read()
    {
        Write("01A-1-01.lif", "1A", writtenSecondsAgo: 30);
        var scanner = NewScanner();

        Assert.Equal(_now - TimeSpan.FromSeconds(30), scanner.Scan(_now).Single().WriteTimeUtc);
    }

    [Fact]
    public void A_new_file_is_read_when_it_has_not_changed_for_the_settle_time()
    {
        var scanner = NewScanner();
        Write("01A-1-01.lif", "1A", writtenSecondsAgo: 0);

        Assert.Empty(scanner.Scan(_now));

        _now += TimeSpan.FromSeconds(1.9);
        Assert.Empty(scanner.Scan(_now));

        _now += TimeSpan.FromSeconds(0.1);
        Assert.Equal(["1A"], scanner.Scan(_now).Select(race => race.RaceNumber));
    }

    [Fact]
    public void The_settle_time_uses_this_computers_clock_not_the_file_time()
    {
        // A network drive's clock can be ahead: the file time is in the future.
        var scanner = NewScanner();
        Write("01A-1-01.lif", "1A", writtenSecondsAgo: -60);

        Assert.Empty(scanner.Scan(_now));

        _now += Settle;
        Assert.Single(scanner.Scan(_now));
    }

    [Fact]
    public void A_changed_file_keeps_its_old_results_until_it_settles_again()
    {
        Write("01A-1-01.lif", "1A", writtenSecondsAgo: 10);
        var scanner = NewScanner();
        var first = scanner.Scan(_now).Single();

        Write("01A-1-01.lif", "1A", writtenSecondsAgo: 0, "1,7,1,TREMBLAY,Julie,Rimouski,45.000");
        Assert.Same(first, scanner.Scan(_now).Single());

        _now += Settle;
        Assert.Equal("TREMBLAY", scanner.Scan(_now).Single().Results.Single().LastName);
    }

    [Fact]
    public void An_unchanged_file_is_not_read_again()
    {
        Write("01A-1-01.lif", "1A", writtenSecondsAgo: 10);
        var scanner = NewScanner();
        var first = scanner.Scan(_now).Single();

        _now += TimeSpan.FromMinutes(1);

        Assert.Same(first, scanner.Scan(_now).Single());
    }

    [Fact]
    public void A_deleted_file_is_no_longer_listed_and_races_are_in_race_number_order()
    {
        Write("10A-1-01.lif", "10A", writtenSecondsAgo: 10);
        Write("02A-1-01.lif", "2A", writtenSecondsAgo: 10);
        Write("03A-1-01.lif", "3A", writtenSecondsAgo: 10);
        var scanner = NewScanner();
        Assert.Equal(["2A", "3A", "10A"], scanner.Scan(_now).Select(race => race.RaceNumber));

        File.Delete(Path.Combine(_folder.Path, "03A-1-01.lif"));

        Assert.Equal(["2A", "10A"], scanner.Scan(_now).Select(race => race.RaceNumber));
    }

    [Fact]
    public void A_file_that_cannot_be_read_keeps_its_old_results_and_is_read_again_later()
    {
        if (OperatingSystem.IsWindows())
        {
            Assert.Skip("Unix file modes only.");
        }
        else
        {
            Write("01A-1-01.lif", "1A", writtenSecondsAgo: 10);
            var scanner = NewScanner();
            var first = scanner.Scan(_now).Single();
            var path = Path.Combine(_folder.Path, "01A-1-01.lif");
            Write("01A-1-01.lif", "1A", writtenSecondsAgo: 10, "1,7,1,TREMBLAY,Julie,Rimouski,45.000");
            File.SetUnixFileMode(path, UnixFileMode.None);
            scanner.Scan(_now);
            _now += Settle;

            Assert.Same(first, scanner.Scan(_now).Single());

            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);

            Assert.Equal("TREMBLAY", scanner.Scan(_now).Single().Results.Single().LastName);
        }
    }

    [Fact]
    public void A_missing_folder_throws()
    {
        var scanner = new LifFolderScanner(Path.Combine(_folder.Path, "missing"), Settle, Reread);

        Assert.Throws<DirectoryNotFoundException>(() => scanner.Scan(_now));
    }

    [Fact]
    public void A_file_that_the_app_wrote_is_read_in_the_next_scan_without_waiting()
    {
        Write("01A-1-01.lif", "1A", writtenSecondsAgo: 60);
        var scanner = NewScanner();
        scanner.Scan(_now);
        Write("01A-1-01.lif", "1A", writtenSecondsAgo: 0, "1,7,1,TREMBLAY,Julie,Rimouski,45.000,,45.000");
        Write("01B-1-01.lif", "1B", writtenSecondsAgo: 0);

        scanner.Settled("01A-1-01.lif");
        scanner.Settled("01B-1-01.lif");

        var races = scanner.Scan(_now);
        Assert.Equal(["1A", "1B"], races.Select(race => race.RaceNumber));
        Assert.Single(races[0].Results);
    }

    [Fact]
    public void Settled_counts_for_the_next_scan_only()
    {
        var scanner = NewScanner();
        Write("01A-1-01.lif", "1A", writtenSecondsAgo: 0);
        scanner.Settled("01A-1-01.lif");
        scanner.Scan(_now);

        _now += TimeSpan.FromSeconds(1);
        Write("01A-1-01.lif", "1A", writtenSecondsAgo: 0, "1,7,1,TREMBLAY,Julie,Rimouski,45.000,,45.000");

        Assert.Empty(scanner.Scan(_now).Single().Results);
    }

    [Fact]
    public void A_changed_time_of_the_same_length_is_read_when_the_file_time_changes()
    {
        // A FinishLynx operator corrects a time: 45.978 becomes 45.987, so the file has the same size.
        Write("01A-1-01.lif", "1A", writtenSecondsAgo: 60, "1,7,1,TREMBLAY,Julie,Rimouski,45.978,,45.978");
        var scanner = NewScanner();
        Assert.Equal("45.978", scanner.Scan(_now).Single().Results.Single().Time);

        _now += TimeSpan.FromSeconds(1);
        Write("01A-1-01.lif", "1A", writtenSecondsAgo: 0, "1,7,1,TREMBLAY,Julie,Rimouski,45.987,,45.987");
        Assert.Equal("45.978", scanner.Scan(_now).Single().Results.Single().Time);

        _now += Settle;
        Assert.Equal("45.987", scanner.Scan(_now).Single().Results.Single().Time);
    }

    [Fact]
    public void A_change_that_keeps_the_size_and_the_file_time_is_read_in_the_reread_after_a_minute()
    {
        // Cheap insurance: a program that keeps the old file time, or a network drive that gives old file details.
        Write("01A-1-01.lif", "1A", writtenSecondsAgo: 60, "1,7,1,TREMBLAY,Julie,Rimouski,45.978,,45.978");
        var scanner = NewScanner();
        scanner.Scan(_now);
        Write("01A-1-01.lif", "1A", writtenSecondsAgo: 60, "1,7,1,TREMBLAY,Julie,Rimouski,45.987,,45.987");

        _now += Reread - TimeSpan.FromSeconds(1);
        Assert.Equal("45.978", scanner.Scan(_now).Single().Results.Single().Time);

        _now += TimeSpan.FromSeconds(1);
        Assert.Equal("45.987", scanner.Scan(_now).Single().Results.Single().Time);
    }

    [Fact]
    public void The_reread_is_a_minute_after_the_last_read()
    {
        Write("01A-1-01.lif", "1A", writtenSecondsAgo: 60, "1,7,1,TREMBLAY,Julie,Rimouski,45.978,,45.978");
        var scanner = NewScanner();
        scanner.Scan(_now);
        _now += Reread;
        scanner.Scan(_now);
        Write("01A-1-01.lif", "1A", writtenSecondsAgo: 120, "1,7,1,TREMBLAY,Julie,Rimouski,45.987,,45.987");

        _now += Reread - TimeSpan.FromSeconds(1);
        Assert.Equal("45.978", scanner.Scan(_now).Single().Results.Single().Time);

        _now += TimeSpan.FromSeconds(1);
        Assert.Equal("45.987", scanner.Scan(_now).Single().Results.Single().Time);
    }

    [Fact]
    public void A_file_that_has_not_settled_is_not_reread()
    {
        Write("01A-1-01.lif", "1A", writtenSecondsAgo: 60, "1,7,1,TREMBLAY,Julie,Rimouski,45.978,,45.978");
        var scanner = NewScanner();
        scanner.Scan(_now);

        _now += Reread;
        Write("01A-1-01.lif", "1A", writtenSecondsAgo: 0, "1,7,1,TREMBLAY,Julie,Rimouski,45.987,,45.987");

        Assert.Equal("45.978", scanner.Scan(_now).Single().Results.Single().Time);
    }

    private LifFolderScanner NewScanner() => new(_folder.Path, Settle, Reread);

    private void Write(string fileName, string raceNumber, double writtenSecondsAgo, params string[] results)
    {
        var path = Path.Combine(_folder.Path, fileName);
        File.WriteAllText(path, $"{raceNumber},1,1,Race,,,,,,,\r\n" + string.Concat(results.Select(line => line + "\r\n")));
        File.SetLastWriteTimeUtc(path, _now - TimeSpan.FromSeconds(writtenSecondsAgo));
    }
}
