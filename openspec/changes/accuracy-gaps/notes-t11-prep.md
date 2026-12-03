# Notes for T11 (release preparation)

Labels: **measured** is a number from a run recorded in this repository or in a review; **fact** is a property of the code or
the spec; **not done** is a follow-up that 0.3.0 does not contain. The spec text is not edited here.

## Winforms, option off

- **measured**: 13 misses in the winforms repository with the option off. 11 come through the Arcade NetCurrent family. The other
  2 are to `Accessibility.ilproj` and its version project, which the fixed oracle now sees (notes-t8.md, and the review).
- **fact**: the spec's number for this case is 11 (spec scenario 92). The difference of 2 is recorded here and is not resolved.

## Evidence-on guard numbers

Source: the tables in docs/performance.md (Debug guard, medians of three rounds of five runs, measured 2026-12-03).

- **measured**: aspnetcore one worker: 63.55 MB before (commit 5fec983), 63.78 MB lean, 68.13 MB with the evidence on.
- **measured**: aspnetcore four workers: 63.99 MB, 64.27 MB, 68.46 MB.
- **measured**: the stored 0.2.0 baseline for aspnetcore is 55.03 MB (fixtures.json). Evidence on is 1.24 times it, against a target
  of 1.20: **not met**. The lean build is 1.16 times it and meets the target.
- **measured**: the wall figures are compared with 5fec983 on the same day, not with the stored baseline.

## Not done in 0.3.0

- **not done**: the quadratic worst cases of the security review (F8 and F10).
- **not done**: a per-run evaluation budget. The limits are per project, per import and per pattern.
- **not done**: the CA1506 headroom. ImportFollower and RunCounters are near the limit of 40 and need a split before they grow.
- **not done**: the Include and Remove handling is duplicated in ItemPass and NamedListPass.
- **not done**: a guard test for the statement-sharing protocol. A per-statement output that is not in the two compared lists
  (SameTail, SameNames) is shared silently.
- **not done**: the evidence model is mirrored four times (Domain record, Application builder, the JSON shape in the Cli, and the
  collector's reader). Each new field touches all four.
