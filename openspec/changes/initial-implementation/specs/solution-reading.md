# Spec: solution reading

How `slnfgen` lists the projects of a solution. It only reads solution files and never edits them.

## Behaviour

- A `.slnx` file is read by `slnfgen` itself with a streaming XML reader. A `.sln` file is read with `Microsoft.VisualStudio.SolutionPersistence`.
- Scenario: a `.slnx` lists a project whose extension is not one the Microsoft library knows (for example `.proj` or `.pyproj`) and has no `Type` attribute. The project is listed like any other, and generation works. It is read as an MSBuild-style XML project. If the file is not XML, the project is reported as a project that failed to parse (`GEN003`) and the run continues.
- Scenario: the same `.slnx` read by `slnfgen` and by the Microsoft library gives the same list of projects in the same order, for every `.slnx` in the sdk, roslyn and aspnetcore fixtures. The `.slnf` files generated from those solutions are byte-identical to the ones generated before this change.
- Solution folders are not projects. A `Project` element is a project when it has a `Path` attribute. `Project` elements are found inside folders at any depth. Paths are normalised the same way as before (forward slashes in the model, relative to the solution directory).
- Scenario: a `.slnx` that is not well-formed XML, has a DTD, has no `Solution` root, or has a `Project` without a `Path` is an input error with the line number (exit 4), never an unhandled exception.
- The size limit for a solution file stays 100 MB, the file must be a regular file, and the reader refuses DTDs and external entities as the project reader does.
- Reading cost grows linearly with the number of projects. The 10,000 and 50,000 project synthetic solutions in `docs/performance.md` are re-measured, and the page reports the new numbers.
- A `.slnx` file may hold at most 200,000 `Project` elements, and a `Path` attribute may be at most 4096 characters. A larger file is an input error (exit 4) naming the limit and the line.
