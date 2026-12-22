using NightPlanner.DataGen.Tests.Fakes;

namespace NightPlanner.DataGen.Tests;

public sealed class DeterminismTests
{
    [Test]
    [Arguments(DataScale.Small)]
    [Arguments(DataScale.Medium)]
    public async Task Generate_ReturnsSameData_WhenOptionsAreEqual(DataScale scale)
    {
        //Act
        string first = DataSetHash.Of(DataSets.Get(scale));
        string second = DataSetHash.Of(DataSets.Generate(scale));

        //Assert
        await Assert.That(second).IsEqualTo(first);
    }

    [Test]
    public async Task Generate_ReturnsOtherData_WhenSeedDiffers()
    {
        //Act
        string other = DataSetHash.Of(DataSets.Generate(DataScale.Small, seed: 7));

        //Assert
        await Assert.That(other).IsNotEqualTo(DataSetHash.Of(DataSets.Small));
    }

    [Test]
    public async Task Generate_ReturnsKnownData_ForDefaultOptions()
    {
        //Act
        string hash = DataSetHash.Of(DataSets.Small);

        //Assert
        await Assert.That(hash).IsEqualTo("986eeaa19be7e0c9d243345d78e1454a0d8ace5caec481c239333a27f99d9b2a");
    }
}