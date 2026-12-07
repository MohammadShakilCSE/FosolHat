# Fosol Hat

Architecture: [docs/architecture.md](docs/architecture.md). Backend developer guide: [docs/backend/README.md](docs/backend/README.md). Backend code style and structure: the `backend-module` skill.

## Documentation

- Every backend module has a `README.md` next to its code (`backend/src/FosolHat.Modules.<Name>/README.md`). When a change adds or changes endpoints, business rules, error codes or tables, update that README in the same pull request.
- When building a module that is still "not started", replace its planned README with real documentation, following the Catalog README as the model, and update the status table in `docs/backend/README.md`.
- Write `///` comments on controller actions, service and repository interfaces, DTOs and entities (they appear in IntelliSense and the Scalar API docs). Use `//` comments only where a reader would ask "why?".

## Git workflow

- Every feature gets its own branch, created from an up-to-date `main`: `feature/<short-name>` (e.g. `feature/catalog-products`). Use `fix/<short-name>` for bug fixes.
- Do all commits for that feature on its branch, never directly on `main`.
- When the work is done, push the branch and open a pull request into `main` on GitHub (`gh pr create`).
- After the user approves the PR, merge it with a merge commit and delete the branch (`gh pr merge --merge --delete-branch`), then update local `main` and delete the local branch.
- Ask before pushing, opening, or merging a pull request; never do any of these without the user's go-ahead.
