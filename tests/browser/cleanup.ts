import { execFileSync } from 'node:child_process';
import { readFileSync } from 'node:fs';

/** Delete only the accounts created by this test and their businesses from the local Compose database. */
export function removeBrowserAccounts(...emails: string[]) {
  // Disposable runs discard the entire test database when their Compose project stops.
  if (process.env.E2E_ISOLATED === '1') return;
  if (
    !emails.length ||
    emails.some(
      (email) => !/^(?:browser|phase2-owner|phase2-shopper)-[a-f\d-]{36}@example\.test$/i.test(email),
    )
  ) {
    throw new Error('Expected fixture account identifiers.');
  }
  const env = Object.fromEntries(
    readFileSync('.env', 'utf8')
      .split(/\r?\n/)
      .filter((line) => /^[A-Z_]+=/.test(line))
      .map((line) => {
        const separator = line.indexOf('=');
        return [line.slice(0, separator), line.slice(separator + 1)];
      }),
  );
  const values = emails.map((_, index) => ":'account_" + index + "'").join(', ');
  const users = '(SELECT "Id" FROM "Users" WHERE "Email" IN (' + values + '))';
  const tenants = '(SELECT "Id" FROM "Tenants" WHERE "CreatedByUserId" IN ' + users + ')';
  const sql =
    [
      'BEGIN',
      'DELETE FROM "AuditLog" WHERE "UserId" IN ' + users + ' OR "TenantId" IN ' + tenants,
      'DELETE FROM "RefreshTokens" WHERE "UserId" IN ' + users,
      'DELETE FROM "PasswordResetTokens" WHERE "UserId" IN ' + users,
      // A timed-out photo upload may prevent the usual API teardown.
      'DELETE FROM "CatalogImages" WHERE "TenantId" IN ' + tenants,
      'DELETE FROM "TenantMemberships" WHERE "UserId" IN ' + users,
      'DELETE FROM "Tenants" WHERE "CreatedByUserId" IN ' + users,
      'DELETE FROM "Users" WHERE "Id" IN ' + users,
      'COMMIT',
    ].join(';\n') + ';\n';
  const variables = emails.flatMap((email, index) => ['-v', 'account_' + index + '=' + email]);
  execFileSync(
    'docker',
    [
      'compose',
      'exec',
      '-T',
      'postgres',
      'psql',
      '-U',
      env.POSTGRES_USER,
      '-d',
      env.POSTGRES_DB,
      '-v',
      'ON_ERROR_STOP=1',
      ...variables,
    ],
    { input: sql, stdio: ['pipe', 'pipe', 'pipe'] },
  );
}
