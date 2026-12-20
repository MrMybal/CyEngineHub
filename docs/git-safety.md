# Git safety and performance

The first CyEngineHub Git milestone is intentionally observation-first.

## Commands used for snapshots

- `git rev-parse` resolves repository and common Git directories;
- `git status --porcelain=v2 --branch` supplies branch and worktree counters;
- `git remote -v` supplies fetch remotes;
- `git lfs track` lists configured LFS patterns.

Read commands run with optional Git locks and terminal prompts disabled. Status
output is parsed as it arrives. CyEngineHub stores aggregate counts, not the potentially
huge list of changed file paths.

## Remote safety

Remote URLs are display metadata only; commands address a remote by its validated
name. Before a snapshot is cached, URL user information, query strings and
fragments are removed so embedded credentials or tokens are not written to the
CyEngineHub database.

At launch, when the Git service is enabled, CyEngineHub checks available
source engines whose installation directory is itself a Git repository.
For a branch with a remote upstream it runs the following once per engine.

    git fetch --no-tags --no-recurse-submodules -- <remote>

The check updates remote-tracking references and compares the local branch
with its upstream. It leaves local branches and working files unchanged.
A detached HEAD, missing upstream or failed fetch leaves the remote status
unverified. The Engines toolbar can repeat this check on demand.

The separate repository fetch action uses the following command.

    git fetch --prune --progress <remote>

## Large repositories and LFS

The full repository inventory runs on request. The startup engine check does
not schedule recurring polls. Repositories shared by several projects or engines
are inspected once during an inventory.

Physical LFS storage enumeration stops after 250,000 objects or five seconds per
repository. The UI prefixes object count and size with `≥` when a result is
partial. No LFS prune or object deletion is implemented.
