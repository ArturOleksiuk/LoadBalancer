#!/usr/bin/env python3
"""Score a Git diff and, in GitHub Actions, expose the inputs to test selection."""

import argparse
import json
import os
import subprocess
from pathlib import Path


def git(*args, stdin=None):
    return subprocess.run(
        ['git', *args], input=stdin, stdout=subprocess.PIPE, check=True,
    ).stdout


def commit(ref):
    return git('rev-parse', '--verify', '--end-of-options', f'{ref}^{{commit}}').decode().strip()


def score_diff(base, head):
    # Disable rename detection so the source and destination areas are both considered.
    diff = git('diff', '--no-ext-diff', '--no-renames', '--numstat', '-z', base, head, '--')
    files = added = deleted = binary = 0
    areas = set()

    for entry in diff.split(b'\0'):
        if not entry:
            continue
        additions, deletions, path_bytes = entry.split(b'\t', 2)
        path = os.fsdecode(path_bytes)
        files += 1
        if additions == b'-':
            binary += 1
        else:
            added += int(additions)
            deleted += int(deletions)

        if path.startswith(('LoadBalancer.Core/', 'LoadBalancer.Console/')):
            areas.add('production')
        if path.startswith('LoadBalancer.Tests/'):
            areas.add('tests')
        if path.startswith(('.github/', '.githooks/', 'scripts/')) or path in {
            '.gitattributes', '.editorconfig', 'global.json', 'LoadBalancer.sln',
            'Directory.Build.props', 'Directory.Build.targets', 'Directory.Packages.props',
        } or Path(path).name.lower() == 'nuget.config' or path.endswith('.csproj'):
            areas.add('ci')

    points = {
        'files': min(20, files * 2),
        'lines': min(25, (added + deleted + 9) // 10),
        'production': 45 if 'production' in areas else 0,
        'tests': 10 if 'tests' in areas else 0,
        'ci': 30 if 'ci' in areas else 0,
    }
    score = min(100, sum(points.values()))
    risk = 'High' if score >= 45 else 'Medium' if score >= 25 else 'Low'
    return {
        'score': score,
        'risk': risk,
        'files': files,
        'added': added,
        'deleted': deleted,
        'binary': binary,
        'points': points,
    }


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--base', required=True, help='Base commit or all-zero SHA for an empty tree')
    parser.add_argument('--head', default='HEAD', help='Current commit (default: HEAD)')
    parser.add_argument('--merge-base', action='store_true', help='Use the common ancestor (for PRs)')
    args = parser.parse_args()

    try:
        head = commit(args.head)
        if args.base in {'0' * 40, '0' * 64} and not args.merge_base:
            base = git('hash-object', '-t', 'tree', '--stdin', stdin=b'').decode().strip()
        else:
            base = commit(args.base)
        if args.merge_base:
            base = git('merge-base', base, head).decode().strip()
        result = score_diff(base, head)
    except subprocess.CalledProcessError as error:
        parser.exit(2, f'Could not score the Git diff (git exited with {error.returncode}).\n')

    print(json.dumps({'base': base, 'head': head, **result}, indent=2))
    if output_path := os.environ.get('GITHUB_OUTPUT'):
        with open(output_path, 'a', encoding='utf-8') as output:
            for key in ('score', 'risk', 'files', 'added', 'deleted', 'binary'):
                print(f'{key}={result[key]}', file=output)


if __name__ == '__main__':
    main()
