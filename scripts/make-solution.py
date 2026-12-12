#!/usr/bin/env python3
"""Writes a .slnx that holds every project file under a repository, for a repository with no single solution.

Each directory that holds a project gets one solution folder, named by its path, so two projects with the same file name in
different folders stay apart. Projects are listed in sorted order and the output is the same on every run. Build output and
hidden folders are skipped. Standard library only.

Usage:
    scripts/make-solution.py --repo DIRECTORY --output FILE

The output must not be inside the repository's tracked files. The script never writes anywhere else.
"""

import argparse
import re
import os
import sys
from xml.sax.saxutils import quoteattr

PROJECT_EXTENSION = ".csproj"
SKIPPED_FOLDERS = {"artifacts", "bin", "node_modules", "obj"}


# The characters that XML 1.0 cannot hold, even as text: the C0 controls except tab, line feed and carriage return, and the two
# non-characters. A folder name with one of them would make the solution not well-formed XML.
XML_FORBIDDEN_CHARACTER = re.compile("[\x00-\x08\x0b\x0c\x0e-\x1f\ufffe\uffff]")


def find_projects(repo):
    """Returns the project paths below the repository, relative to it with forward slashes, sorted."""
    projects = []
    for directory, folders, files in os.walk(repo):
        folders[:] = sorted(
            folder for folder in folders if not folder.startswith(".") and folder not in SKIPPED_FOLDERS
        )
        for name in files:
            if name.endswith(PROJECT_EXTENSION):
                relative = os.path.relpath(os.path.join(directory, name), repo)
                projects.append(relative.replace(os.sep, "/"))
    return sorted(projects)


def render(projects):
    """Returns the .slnx text: projects at the root first, then one solution folder per directory with projects."""
    root_projects = []
    by_directory = {}
    for project in projects:
        directory, _, _ = project.rpartition("/")
        if directory:
            by_directory.setdefault(directory, []).append(project)
        else:
            root_projects.append(project)

    lines = ["<Solution>"]
    for project in root_projects:
        lines.append(f"  <Project Path={quoteattr(project)} />")
    for directory in sorted(by_directory):
        lines.append(f"  <Folder Name={quoteattr('/' + directory + '/')}>")
        for project in by_directory[directory]:
            lines.append(f"    <Project Path={quoteattr(project)} />")
        lines.append("  </Folder>")
    lines.append("</Solution>")
    return "\n".join(lines) + "\n"


def main(argv):
    parser = argparse.ArgumentParser(description="Write a .slnx that holds every project file under a repository.")
    parser.add_argument("--repo", required=True, help="the repository folder to scan")
    parser.add_argument("--output", required=True, help="the .slnx file to write")
    arguments = parser.parse_args(argv)

    if not os.path.isdir(arguments.repo):
        sys.stderr.write(f"make-solution: '{arguments.repo}' is not a folder\n")
        return 2

    projects = find_projects(arguments.repo)
    if not projects:
        sys.stderr.write(f"make-solution: no {PROJECT_EXTENSION} file under '{arguments.repo}'\n")
        return 1

    refused = [project for project in projects if XML_FORBIDDEN_CHARACTER.search(project)]
    if refused:
        sys.stderr.write(
            f"make-solution: refusing {len(refused)} project path(s) with a control character that XML cannot hold, "
            f"the first is {ascii(refused[0])}; rename the folder\n"
        )
        return 2

    with open(arguments.output, "w", encoding="utf-8", newline="\n") as output:
        output.write(render(projects))
    print(f"make-solution: wrote {len(projects)} projects to {arguments.output}")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
