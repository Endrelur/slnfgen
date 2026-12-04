# T7 notes: named item lists (G9, G10)

## Plan (written before the code)

Files (`src/SlnfGen.Infrastructure/Projects/Evaluation/`):

- `DocumentParser.cs` (`ReadItemOrSkip`): a named element with `Remove` is kept as well as one with `Include`. A named
  `Update` is not kept: it never changes which items a list holds, so keeping it would cost a statement per
  `<None Update=... />` in every project for no effect (scenario 42 pins that it changes nothing).
- `ItemListNames.cs`: the names read by a `ProjectReference` `Include` or `Exclude`, closed over the lists that a read
  list's own `Include`, `Exclude` or `Remove` reads. The pseudo-name `@Name` of a list read for the relevance closure.
- New `NamedItemLists.cs` (per evaluation, never shared): name to entries; an entry is a full path or a wildcard pattern
  with its excludes, and whether its condition was decided. New `ItemListExpression.cs`: splits an `Include` that reads
  `@(Name)` into list references and literal parts at the top-level `;`; a transform, a separator argument, metadata, or
  a list reference glued to other text is not decided (GEN006). New `NamedListPass.cs`: the list half of the item pass
  (CA1506: `ItemPass` stays below its coupling limit).
- `ItemPass.cs`: `ApplyNamedItem` applies `Include` and `Remove` of every read list; `ApplyInclude` expands
  `@(Name)` parts through the lists; `ExcludesOf` reads the same lists.
- Relevance: `SiteReads.cs` adds the pseudo-name `@Name` for each list that a `ProjectReference` or a read list reads;
  `FileOutline.cs` indexes the named items of a file lazily, by `@Name`, only when a closure asks for one;
  `ChainRelevance.cs`, `ProjectRelevance.cs` and `TreeFacts.cs` treat a named item of a relevant list as a definition
  of its pseudo-name, so its condition's and value's reads are closed, and an import whose tree declares such a list
  stays on the slice. `RelevantNames` in the all-names seam treats every list as relevant.

Cross-file data structure: no new cross-file structure. The relevance closure carries `@AnalyzerReference` from the
chain (the `ProjectReference` in `eng/MSBuild/Analyzers.targets`) to each project body, whose `AnalyzerReference`
items are then seeds; the item pass sees all deferred items of the evaluation in document order.

Evaluation order: MSBuild evaluates all properties, then all static items in document order across the imports (pass
2), and items inside targets only when the target runs. The property pass already defers every static item in document
order with the import position respected (`PropertyPass.Walk`), and the parser skips `Target` bodies. So a list that the
body declares is complete when Directory.Build.targets (imported after the body) reads it (scenario 89), a reader in
Directory.Build.props sees nothing that the body declares (scenario 90), and a reader in a file that the body imports
before its own items sees only the items declared above the import.

Cost: a project whose files read no `@(Name)` in a `ProjectReference` gets no pseudo-name, so the named-item index is
never built, the closure, the slice and the item pass are as before; the only added work is a `@(` search in the texts
of `ProjectReference` items that the relevance reads once per site, and the `Remove` statements that the parser now
keeps.

Limits (untrusted repository files), as implemented in `NamedItemLists.cs`:

- At most 50,000 entries added over all lists of one evaluation (`MaxEntries`, the wildcard match cap). The `Include`
  that would pass it empties its list, which stays not decided: GEN006 at that item, and a `ProjectReference` that
  includes the list follows nothing of it and reports GEN006 too.
- At most 1,000,000 comparisons of an entry with a pattern for the `Remove` and `Exclude` of the lists in one
  evaluation (`MaxComparisons`); beyond it the removal is not applied, its entries become uncertain (followed by an
  `Include`, not used by an `Exclude`), and GEN006 says so.
- At most 256 excludes on one wildcard entry (`MaxExcludesPerEntry`; its `Exclude`, the `Exclude` of each re-include
  that copies it, and later removals), then the entry is uncertain and keeps the excludes it had. The cap is checked on
  every path that copies excludes (security review F9: re-includes that copied `@(E)` into each doubled entry reached 8 GB).
- At most 1,000,000 exclude patterns stored by all copies in one evaluation (`MaxStoredExcludes`, the comparison budget:
  each stored pattern costs at least one comparison when read); an entry past it is uncertain, GEN006 says so.
- An `Exclude="@(L)"` whose wildcard entries expand to more than 50,000 paths (`MaxEntries`) is not decided and
  excludes nothing (GEN006).
- Patterns are matched with `GlobPattern` (no regular expression; one backtrack point per segment, so cost is the
  product of the lengths); a removal pattern with more than 64 segments after its first wildcard is not applied
  (GEN006). Wildcard entries are expanded by the run's wildcard cache (50,000 matches, 64 segments).
- A list reads itself as it is at that point, as MSBuild does, so self-reference only grows it to the entry cap.
  Transforms are never evaluated, so two lists that transform each other cannot loop. The list names come from the
  statements of the files read, which the import limits already bound.

Decisions:

- `Update` of a named list is not kept by the parser (see above); scenario 42's test pins that it changes nothing.
- A whole list that no item declares is empty and silent, as MSBuild and scenarios 90 and 91 require. The existing test
  `ItemTransformInInclude_HasNoEdgeAndIsReported` used `@(Other)` with no `Other` item and expected GEN006; it now uses a
  real transform, as its name says.
- `@(ProjectReference)` read as a list is not decided (GEN006): the references are not a named list of the pass.
- An entry of a list whose condition, or a removal of it, is not decided stays in the list as uncertain: an `Include`
  follows it (with GEN006), an `Exclude` does not exclude it, so no reference is dropped on doubt.
- A reader of a transform now says "a transform, a separator or other text around an item list is not evaluated" in
  place of "item lists are not evaluated", which is no longer true.

## Measured (2026-12-03, merge head 6d5d3fe Release publish = "old", bdb3d0a Release publish = "new")

Union oracle (`scripts/msbuild_closure.py --union Configuration=Debug,Release`), found/missed/extra pairs:

| Repository | Starts | old | new |
|---|---|---|---|
| dotnet/extensions (RepoRoot, sandbox all-projects.slnx) | 10-start sample | 57/54/0 | 111/0/0 |
| dotnet/extensions, all starts (scenario 94) | 155 | 971/120/0 | 1091/0/0 |
| dotnet/aspire | 10-start sample | 45/22/3 | 45/22/3 |
| dotnet/aspire | all 471 | 2189/1370/92 | 2189/1370/92 |
| orleans, jellyfin, SkiaSharp, OrchardCore, PowerShell, nunit, Avalonia, azure-functions-host | 10-start samples | 166/0/0, 90/0/0, 31/0/12, 193/0/0, 32/0/8, 31/0/0, 188/0/0, 19/0/0 | the same |

The aspire misses are not named lists: ProjectReference items in playground/Directory.Build.targets and eng/Testing.targets,
a ConfigurationSchemaGenerator path property, and `@(_CandidateProjectReference->Exists())` (a transform, which stays not
decided) in tests/Shared/RepoTesting/Aspire.RepoTesting.targets:61-62.

Hand-made repositories (every project a start, union oracle): o8 6/0/0, o9 6/0/0, o13 3/0/0, s42 5/0/0, s90 2/0/0,
s91 7/0/0, nested 6/0/0, order 5/0/0, relevance 6/0/0, selfref 5/0/0, wildremove 5/0/0 (old: 1 to 2 missed in each but
s90); transform 4/1/0 with one GEN006 in both, as scenario 41 requires.

Edges vs old, one filter per project and the sample configs: garnet, iot, sdk, roslyn identical; aspnetcore identical but
Identity.FunctionalTests (83 -> 99 projects, nothing lost): its body has `<TestAssetProjectReference Include=
"..\..\testassets\Identity.DefaultUI.WebSite\Identity.DefaultUI.WebSite.csproj" .../>` (line 18) and an unconditioned
static `<ProjectReference Include="@(TestAssetProjectReference)" />` (line 21), so the website and its closure are project
references of every evaluation. The oracle cannot judge it: every aspnetcore evaluation fails without a build
(MSB4019, artifacts/bin/GenerateFiles/Directory.Build.props).

aspnetcore single-worker guard, in-process Debug, medians of six alternating cells: 6d5d3fe 384.2 ms / 63.04 MB, bdb3d0a
392.4 ms / 63.03 MB.
