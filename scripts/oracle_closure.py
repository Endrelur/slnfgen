#!/usr/bin/env python3
"""Computes independent expectations for one solution, using only the Python standard library.

The oracle reads the .slnx and each project file with ElementTree and applies the rules of the config format and the
generate spec. It does not use the code of slnfgen. A reference is an element named ProjectReference or Import. The
rules are:

- A ProjectReference without Include (Update or Remove) adds no edge.
- An Include with an item transform (@() ) or a wildcard (* or ?) is skipped.
- A property $(Name) is replaced from the built-in directory properties or from the user properties. A user property is
  text. A user property that is a path (".", "..", a leading separator or drive letter, or any separator) is an absolute
  folder with a trailing separator, resolved against the configuration folder. Any other user property is used as written.
  A reference with a property that has no value is skipped.
- A condition is ignored, and the reference still adds its edge.
- An edge is kept only when its target is a project of the solution. A target outside the solution is counted once for
  each (project, target) pair.
- Project names match case-insensitively. Glob patterns match case-insensitively against the path, with and without
  the extension.

Usage:
    scripts/oracle_closure.py SOLUTION [--start NAME_OR_PATH] [--exclude GLOB] [--property NAME=VALUE]
                               [--config-dir DIRECTORY]

--config-dir is the folder that a relative property path is resolved against. It defaults to the solution folder, which is
where the fixtures put their configuration in the expectations.

The output is JSON. The integration tests compare the numbers with the ones recorded in fixtures.json.
"""

import argparse
import json
import os
import posixpath
import re
import sys
import xml.etree.ElementTree as ElementTree
from collections import Counter

PROPERTY_PATTERN = re.compile(r"\$\(([A-Za-z_][A-Za-z0-9_.-]*)\)")
BUILT_IN_PROPERTIES = ("MSBuildThisFileDirectory", "MSBuildProjectDirectory")


def local_name(tag):
    return tag.rsplit("}", 1)[-1]


def normalise(path):
    return posixpath.normpath(path.replace("\\", "/"))


def parse_xml(path):
    # The inputs are the pinned upstream checkouts in .fixtures, and expat does not fetch external entities.
    return ElementTree.parse(path).getroot()


def solution_projects(solution_path):
    """Returns the solution folder and the project paths keyed by lower case path, as written in the solution."""
    solution_directory = os.path.dirname(os.path.abspath(solution_path))
    projects = {}
    for element in parse_xml(solution_path).iter():
        if local_name(element.tag) != "Project" or element.get("Path") is None:
            continue
        relative = normalise(element.get("Path"))
        projects.setdefault(relative.lower(), relative)
    return solution_directory, projects


def is_path_like(value):
    """Mirrors the rule of the tool: a path is '.' or '..', a leading separator or drive letter, or any separator."""
    if value in (".", ".."):
        return True
    if value[:1] in ("/", "\\"):
        return True
    if len(value) >= 2 and value[0].isascii() and value[0].isalpha() and value[1] == ":":
        return True
    return "/" in value or "\\" in value


def config_relative_properties(properties, config_directory):
    """Resolves each path-like user property against the configuration folder, with a trailing separator. Other values
    are used as written."""
    resolved = {}
    for name, value in properties.items():
        if not is_path_like(value):
            resolved[name] = value
            continue
        if value[:1] in ("/", "\\") or (len(value) >= 2 and value[1] == ":"):
            folder = normalise(value)
        else:
            folder = normalise(os.path.join(config_directory, value.replace("\\", "/")))
        resolved[name] = folder if folder.endswith("/") else folder + "/"
    return resolved


def expand_properties(text, project_directory, properties):
    """Returns the text with every property replaced, or None when a property has no value."""
    undefined = []

    def replace(match):
        name = match.group(1)
        if name in BUILT_IN_PROPERTIES:
            return project_directory + os.sep if name == "MSBuildThisFileDirectory" else project_directory
        if name in properties:
            return properties[name]
        undefined.append(name)
        return match.group(0)

    expanded = PROPERTY_PATTERN.sub(replace, text)
    if undefined or "$(" in expanded:
        return None
    return expanded


def glob_to_regex(pattern):
    normalised = pattern.replace("\\", "/")
    regex = ""
    index = 0
    while index < len(normalised):
        if normalised.startswith("**/", index):
            regex += "(?:.*/)?"
            index += 3
        elif normalised.startswith("**", index):
            regex += ".*"
            index += 2
        elif normalised[index] == "*":
            regex += "[^/]*"
            index += 1
        elif normalised[index] == "?":
            regex += "[^/]"
            index += 1
        else:
            regex += re.escape(normalised[index])
            index += 1
    return re.compile(regex, re.IGNORECASE)


def is_plain_name(pattern):
    return "/" not in pattern and "\\" not in pattern and "*" not in pattern


def pattern_matches(pattern, project_path):
    if is_plain_name(pattern):
        name = posixpath.splitext(posixpath.basename(project_path))[0]
        return name.lower() == pattern.lower()
    without_extension = posixpath.splitext(project_path)[0]
    regex = glob_to_regex(pattern)
    return bool(regex.fullmatch(project_path) or regex.fullmatch(without_extension))


def strongly_connected_cycles(nodes, edges):
    """Counts the groups of two or more projects that reference each other, by mutual reachability."""
    reachable = {}
    for node in nodes:
        seen = {node}
        frontier = [node]
        while frontier:
            current = frontier.pop()
            for target in edges.get(current, ()):
                if target not in seen:
                    seen.add(target)
                    frontier.append(target)
        reachable[node] = seen
    groups = set()
    for node in nodes:
        group = frozenset(other for other in reachable[node] if node in reachable[other])
        if len(group) > 1:
            groups.add(group)
    return len(groups)


def closure(start_keys, edges):
    reached = set(start_keys)
    frontier = list(start_keys)
    while frontier:
        current = frontier.pop()
        for target in edges.get(current, ()):
            if target not in reached:
                reached.add(target)
                frontier.append(target)
    return reached


def read_project(project_file, solution_directory, properties, counts, outside_pairs, edges_out, key, keys):
    """Reads one project file, fills the counts, and records its edges and its references outside the solution."""
    try:
        root = parse_xml(project_file)
    except (ElementTree.ParseError, OSError):
        counts["unparseableProjects"] += 1
        return
    project_directory = os.path.dirname(project_file)
    for element in root.iter():
        name = local_name(element.tag)
        if name == "Import" and element.get("Project") is not None:
            counts["importReferences"] += 1
            continue
        if name != "ProjectReference":
            continue
        include = element.get("Include")
        if include is None:
            if element.get("Update") is not None or element.get("Remove") is not None:
                counts["updateOrRemoveReferences"] += 1
            else:
                counts["missingIncludeReferences"] += 1
            continue
        if element.get("Condition") is not None:
            counts["conditionedReferences"] += 1
        if "@(" in include:
            counts["transformReferences"] += 1
            continue
        if "*" in include or "?" in include:
            counts["wildcardReferences"] += 1
            continue
        expanded = expand_properties(include, project_directory, properties)
        if expanded is None:
            counts["undefinedPropertyReferences"] += 1
            continue
        absolute = os.path.normpath(os.path.join(project_directory, expanded.replace("\\", "/")))
        target = normalise(os.path.relpath(absolute, solution_directory))
        if target.lower() in keys:
            edges_out.setdefault(key, []).append(target.lower())
            if target != keys[target.lower()]:
                counts["caseOnlyMismatchReferences"] += 1
        else:
            outside_pairs.add((key, target.lower()))


def run(solution_path, starts, excludes, properties, config_directory=None):
    solution_directory, projects = solution_projects(solution_path)
    keys = {lower: relative for lower, relative in projects.items()}
    resolved_properties = config_relative_properties(properties, config_directory or solution_directory)
    counts = Counter()
    outside_pairs = set()
    edges = {}
    for key, relative in keys.items():
        project_file = os.path.join(solution_directory, relative.replace("/", os.sep))
        read_project(project_file, solution_directory, resolved_properties, counts, outside_pairs, edges, key, keys)

    start_keys = {key for key, relative in keys.items() if any(pattern_matches(s, relative) for s in starts)}
    excluded_keys = {key for key, relative in keys.items() if any(pattern_matches(e, relative) for e in excludes)}
    kept_keys = set(keys) - excluded_keys
    excluded_edges = sum(
        1 for source in kept_keys for target in edges.get(source, ()) if target in excluded_keys
    )

    names = Counter(posixpath.splitext(posixpath.basename(relative))[0].lower() for relative in keys.values())
    duplicated_names = [name for name, count in names.items() if count > 1]

    return {
        "projectsInSolution": len(keys),
        "startProjects": sorted(keys[key] for key in start_keys),
        "withoutDependencies": len(start_keys),
        "withDependencies": len(closure(start_keys, edges)),
        "noTests": len(kept_keys) if excludes else len(keys),
        "excludedReferencesFromKept": excluded_edges,
        "outsideSolutionReferences": len(outside_pairs),
        "cycles": strongly_connected_cycles(list(keys), edges),
        "duplicatedNames": len(duplicated_names),
        "referencesWithCaseOnlyMismatch": counts["caseOnlyMismatchReferences"],
        "importReferences": counts["importReferences"],
        "conditionedReferences": counts["conditionedReferences"],
        "wildcardReferences": counts["wildcardReferences"],
        "transformReferences": counts["transformReferences"],
        "undefinedPropertyReferences": counts["undefinedPropertyReferences"],
        "updateOrRemoveReferences": counts["updateOrRemoveReferences"],
        "missingIncludeReferences": counts["missingIncludeReferences"],
        "unparseableProjects": counts["unparseableProjects"],
    }


def parse_properties(assignments):
    properties = {}
    for assignment in assignments:
        name, separator, value = assignment.partition("=")
        if not separator:
            raise SystemExit(f"--property expects NAME=VALUE, got '{assignment}'")
        properties[name] = value
    return properties


def main(argv):
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("solution")
    parser.add_argument("--start", action="append", default=[], help="a project name or path, repeatable")
    parser.add_argument("--exclude", action="append", default=[], help="a glob or name, repeatable")
    parser.add_argument("--property", action="append", default=[], help="NAME=VALUE, repeatable")
    parser.add_argument("--config-dir", default=None, help="folder that relative property paths resolve against")
    arguments = parser.parse_args(argv)
    result = run(
        arguments.solution,
        arguments.start,
        arguments.exclude,
        parse_properties(arguments.property),
        arguments.config_dir,
    )
    json.dump(result, sys.stdout, indent=2, sort_keys=True)
    sys.stdout.write("\n")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
