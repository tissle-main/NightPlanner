using NightPlanner.Domain.Common;
using NightPlanner.Domain.Programs;

namespace NightPlanner.Domain.Tests.Programs;

public sealed class ScienceProgramTests
{
    #region Static
    /// <summary>Creates the program from the rule I9 example in spec section 3: Allocated 600, Used 420, Reserved 150.</summary>
    private static ScienceProgram CreateI9Example()
    {
        ScienceProgram program = new("Exoplanet transits", ProgramCategory.A, "pi-1", allocatedMinutes: 600);
        program.Reserve(570);
        program.Consume(420);
        return program;
    }
    #endregion

    #region Instance
    [Test]
    public async Task Reserve_FillsQuotaExactly()
    {
        //Arrange
        ScienceProgram program = CreateI9Example();

        //Act
        program.Reserve(30);

        //Assert
        await Assert.That(program.ReservedMinutes).IsEqualTo(180);
        await Assert.That(program.RemainingMinutes).IsEqualTo(0);
    }

    [Test]
    public async Task Reserve_Throws_WhenQuotaWouldBeExceeded()
    {
        //Arrange
        ScienceProgram program = CreateI9Example();

        //Act
        DomainException exception = Assert.Throws<DomainException>(void() =>
        {
            program.Reserve(45);
        });

        //Assert
        await Assert.That(exception.Code).IsEqualTo(ErrorCodes.QuotaExceeded);
        await Assert.That(exception.Kind).IsEqualTo(DomainErrorKind.Conflict);
        await Assert.That(program.ReservedMinutes).IsEqualTo(150);
    }

    [Test]
    public async Task Consume_MovesMinutesFromReservedToUsed()
    {
        //Arrange
        ScienceProgram program = CreateI9Example();

        //Act
        program.Consume(60);

        //Assert
        await Assert.That(program.UsedMinutes).IsEqualTo(480);
        await Assert.That(program.ReservedMinutes).IsEqualTo(90);
    }

    [Test]
    public async Task Release_Throws_WhenMoreThanReserved()
    {
        //Arrange
        ScienceProgram program = CreateI9Example();

        //Act
        DomainException exception = Assert.Throws<DomainException>(void() =>
        {
            program.Release(151);
        });

        //Assert
        await Assert.That(exception.Code).IsEqualTo(ErrorCodes.QuotaNotReserved);
    }

    [Test]
    [Arguments(0)]
    [Arguments(-5)]
    public async Task Reserve_Throws_WhenMinutesAreNotPositive(int minutes)
    {
        //Arrange
        ScienceProgram program = CreateI9Example();

        //Act
        DomainException exception = Assert.Throws<DomainException>(void() =>
        {
            program.Reserve(minutes);
        });

        //Assert
        await Assert.That(exception.Code).IsEqualTo(ErrorCodes.QuotaMinutesInvalid);
    }

    [Test]
    public async Task Constructor_Throws_WhenCategoryIsUnknown()
    {
        //Act
        DomainException exception = Assert.Throws<DomainException>(static void() =>
        {
            _ = new ScienceProgram("Survey", (ProgramCategory)7, "pi-1", allocatedMinutes: 600);
        });

        //Assert
        await Assert.That(exception.Code).IsEqualTo(ErrorCodes.ProgramCategoryInvalid);
    }
    #endregion
}