namespace SlnfGen.IntegrationTests.Support;

/// <summary>
/// The numbers that one pinned fixture must produce: the values the tool showed on the pinned commit, and the values the
/// independent oracle computed from the same files.
/// </summary>
/// <param name="Observed">The per-filter project counts and the finding counts that the tool produced.</param>
/// <param name="Oracle">The counts that scripts/oracle_closure.py computed from the project files.</param>
/// <param name="DoctorExitCode">The exit code that doctor returns on the pinned commit: 0 when it reports no error, 3 when it reports one.</param>
internal sealed record FixtureExpectations(ObservedNumbers Observed, OracleNumbers Oracle, int DoctorExitCode);
