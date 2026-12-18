using FinishImageExporter.Core.Lynx;

namespace FinishImageExporter.Tests.Lynx;

public class LifRaceKeyTests
{
    [Fact]
    public void The_first_line_gives_the_round_and_the_heat()
    {
        var race = LifFile.Parse("38D-2-03.lif", "38D,2,3,\"M 1000 Semi\",,,,,,,9:12:00.7395\r\n");

        Assert.Equal((2, 3), (race.Round, race.Heat));
    }

    [Fact]
    public void Finishers_are_the_results_with_a_time()
    {
        var race = LifFile.Parse("1A-1-01.lif", "1A,1,1,Final\r\n1,28,4,DEROME,Emily,Longueuil,2:47.652,,2:47.652\r\nDNF,29,5,X,Y,Z,,,\r\nDQ,30,2,X,Y,Z,,,\r\n");

        Assert.Equal([4], race.Finishers.Select(result => result.Lane));
    }
}
