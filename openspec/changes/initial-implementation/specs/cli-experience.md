# Spec: CLI experience

- Built with Spectre.Console.Cli. Command and option help come from the command definitions, with examples validated at startup.
- While running on an interactive terminal: one live progress display with a spinner and a progress bar per phase (reading projects advances per project and works with `--parallel`; writing filters advances per filter). Final summary is a table.
- Animations are off when stdout is redirected, when `CI` is set, when `NO_COLOR` is set, with `--no-animation`, and with `--format json`. Output is then plain lines with the same information.
- Verbosity: `-v` also shows the elapsed time, information findings and the full diff. `-q` shows warnings and errors only.
- Text shown to the user never contains terminal control characters: C0 control characters (including ESC) from file names, project names and messages are removed or replaced before printing.
- Every command accepts `--format text|json`.
- Errors are shown as one clear message, the cause, and a fix hint. No stack traces unless `-v` is set and an unexpected error happened.

## Scenarios

- GIVEN a test console with no terminal capability WHEN `generate` runs THEN no spinner or progress control characters appear in output.
- GIVEN `--format json` THEN stdout is a single valid JSON document and nothing else.
- GIVEN an unknown option THEN the exit code is 2, and the message names the option and shows the usage line.
- GIVEN output that is not an interactive terminal (redirected, piped, CI) THEN no line is wrapped, so every path and message stays on one line.
