namespace SlnfGen.Cli.Tests.Support;

/// <summary>
/// Groups the substitutes of every use case and the schema provider, so that a host can register them all at once.
/// </summary>
internal sealed class UseCaseSubstitutes
{
    /// <summary>
    /// Creates the substitutes with their default results.
    /// </summary>
    public UseCaseSubstitutes()
    {
        Generate = new GenerateSubstitute();
        Doctor = new DoctorSubstitute();
        Init = new InitSubstitute();
        Schema = new SchemaSubstitute();
        Update = new UpdateSubstitute();
    }

    /// <summary>
    /// Gets the generate use case substitute.
    /// </summary>
    public GenerateSubstitute Generate
    {
        get;
    }

    /// <summary>
    /// Gets the doctor use case substitute.
    /// </summary>
    public DoctorSubstitute Doctor
    {
        get;
    }

    /// <summary>
    /// Gets the init use case substitute.
    /// </summary>
    public InitSubstitute Init
    {
        get;
    }

    /// <summary>
    /// Gets the update use case substitute.
    /// </summary>
    public UpdateSubstitute Update
    {
        get;
    }

    /// <summary>
    /// Gets the schema provider substitute.
    /// </summary>
    public SchemaSubstitute Schema
    {
        get;
    }
}
