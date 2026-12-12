namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// One read of an undefined property: the parsed file, the line and the name, compared by identity so that recording and
/// finding a read never hashes a string.
/// </summary>
/// <param name="File">The file of the read, as the run parsed it.</param>
/// <param name="Line">The line of the read.</param>
/// <param name="Name">The property name, as the parsed text holds it.</param>
internal readonly record struct SiteRead(SourceFile File, int Line, string Name);
