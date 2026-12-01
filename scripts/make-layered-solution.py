#!/usr/bin/env python3
"""Writes a synthetic layered solution for timing slnfgen at scale. Standard library only.

Usage:
  scripts/make-layered-solution.py <out_dir> --projects N [--layer-size 1000] [--references 5] [--filters 0]

The solution has N projects in layers of --layer-size. Each project in a layer references --references projects in the
next layer, so the graph is acyclic and the last layer has no references. Project folders are named L<layer>_<index>.
With --filters K the config holds K filters, each including one layer-0 project with its dependencies and excluding
the layer-3 folder. The exclusion makes selected projects reference excluded ones, which produces SEL002 findings.
The output is not meant to build; slnfgen reads the files and never runs MSBuild.
"""
import argparse
import json
import os

SLNX_HEADER = "<Solution>"
PROJECT_TEMPLATE = """<Project Sdk="Microsoft.NET.Sdk">
  <ItemGroup>
{references}  </ItemGroup>
</Project>
"""
REFERENCE_TEMPLATE = '    <ProjectReference Include="../{name}/{name}.csproj" />\n'


def project_name(layer, index):
    return f"L{layer:02d}_{index:05d}"


def main():
    parser = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    parser.add_argument("out_dir")
    parser.add_argument("--projects", type=int, required=True)
    parser.add_argument("--layer-size", type=int, default=1000)
    parser.add_argument("--references", type=int, default=5)
    parser.add_argument("--filters", type=int, default=0)
    args = parser.parse_args()

    if args.projects % args.layer_size != 0:
        parser.error("--projects must be a multiple of --layer-size")
    layers = args.projects // args.layer_size
    if args.filters > args.layer_size:
        parser.error("--filters must not exceed --layer-size")

    os.makedirs(args.out_dir, exist_ok=True)
    solution_lines = [SLNX_HEADER]
    for layer in range(layers):
        for index in range(args.layer_size):
            name = project_name(layer, index)
            references = ""
            if layer + 1 < layers:
                for step in range(args.references):
                    target = project_name(layer + 1, (index + step) % args.layer_size)
                    references += REFERENCE_TEMPLATE.format(name=target)
            folder = os.path.join(args.out_dir, name)
            os.makedirs(folder, exist_ok=True)
            with open(os.path.join(folder, f"{name}.csproj"), "w", encoding="utf-8", newline="\n") as project:
                project.write(PROJECT_TEMPLATE.format(references=references))
            solution_lines.append(f'  <Project Path="{name}/{name}.csproj" />')
    solution_lines.append("</Solution>")
    with open(os.path.join(args.out_dir, "Layered.slnx"), "w", encoding="utf-8", newline="\n") as solution:
        solution.write("\n".join(solution_lines) + "\n")

    if args.filters > 0:
        filters = []
        for k in range(args.filters):
            filters.append({
                "name": f"f{k:02d}",
                "output": {"directory": "filters"},
                "include": [{"project": project_name(0, k), "withDependencies": True}],
                "exclude": [{"project": "**/L03_*/**", "withDependencies": False}],
            })
        config = {"solution": "Layered.slnx", "filters": filters}
        with open(os.path.join(args.out_dir, "slnfgen.json"), "w", encoding="utf-8", newline="\n") as config_file:
            json.dump(config, config_file, indent=2)
            config_file.write("\n")

    print(f"wrote {args.projects} projects in {layers} layers to {args.out_dir} (filters: {args.filters})")


if __name__ == "__main__":
    main()
