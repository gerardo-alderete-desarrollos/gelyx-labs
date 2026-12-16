# Playwright e2e

The suite runs against a real API + web stack, so it needs a disposable database.

## Prerequisites

- Postgres (docker-compose in `api/` or any local instance) and the API running on `http://localhost:5000`.
- Start the API with `ASPNETCORE_ENVIRONMENT=Testing` so the auth rate limit (10/min) is lifted; otherwise repeated logins get locked.
- Seed the admin (`SEED_ADMIN_EMAIL`, `SEED_ADMIN_PASSWORD`) and disable the forced first-login password change:

```sql
update users set must_change_password = false;
```

## Environment

```bash
E2E_ADMIN_EMAIL=admin@example.test \
E2E_ADMIN_PASSWORD="..." \
API_BASE_URL=http://localhost:5000/api/v1 \
pnpm test:e2e
```

`E2E_SUPPORT_EMAIL` / `E2E_SUPPORT_PASSWORD` are optional: specs that need a Soporte account are skipped without them.

If port 3000 is taken by another dev server, run on a free port: `E2E_PORT=3100 pnpm test:e2e`.

## Notes

- Specs run serially (`workers: 1`) because they share the admin account and global configuration.
- After a failed run, recreate the database before retrying: the flows create users, roles and payments.
- In dev mode the first visit to a route compiles it and can take 20s+: assertions that navigate to new routes use long timeouts, and clicks wait for hydration (`networkidle`).
- `client-project-quote-flow.spec.ts` covers the public quote request, the project, the final quote and the payment plan.
- `system-modules-access.spec.ts` covers the security rule: a standard user cannot open users/roles/permissions/audit by direct URL.
- `admin-users-permissions.spec.ts` is the legacy end-to-end matrix spec. It is stateful and long; if it fails midway, recreate the database and rerun. Digital signatures need the OTP email and are covered by the API tests.
