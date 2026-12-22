import { Client } from 'pg';
import { pgConfig } from './config';

/**
 * Removes only accounts this suite is allowed to create.
 * Artist profiles and Identity role rows cascade from AspNetUsers.
 * Do not widen this predicate.
 */
const DELETE_E2E_USERS_SQL = `
DELETE FROM "AspNetUsers"
WHERE "NormalizedEmail" LIKE 'NUMAISH.E2E.%@EXAMPLE.LOCAL'
`;

export async function deleteE2EUsers(): Promise<number> {
  const client = new Client(pgConfig());
  await client.connect();
  try {
    const result = await client.query(DELETE_E2E_USERS_SQL);
    return result.rowCount ?? 0;
  } finally {
    await client.end();
  }
}
