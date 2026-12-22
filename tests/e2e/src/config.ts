import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import type { ClientConfig } from 'pg';

export const baseURL = process.env.NUMAISH_BASE_URL ?? 'http://127.0.0.1:5131';
export const mailpitApi = process.env.MAILPIT_API ?? 'http://127.0.0.1:8025/api/v1';

const userSecretsId = '91fa1b04-8961-4ade-8396-78dddbe8ee1b';
const repoRoot = path.resolve(__dirname, '../../..');

/** Addresses created by this suite. Identity stores the normalized form in uppercase. */
export const e2eEmailPattern = /^numaish\.e2e\.[a-z0-9]+@example\.local$/i;

export const testPassword = 'NumaishE2e1';
export const replacementPassword = 'NumaishE2e2';

let emailSequence = 0;

export function uniqueEmail(): string {
  emailSequence += 1;
  const stamp = `${Date.now().toString(36)}${emailSequence.toString(36)}`;
  const email = `numaish.e2e.${stamp}@example.local`;
  if (!e2eEmailPattern.test(email)) {
    throw new Error(`Refusing to use an address outside the e2e pattern: ${email}`);
  }
  return email;
}

export function pgConfig(): ClientConfig {
  return parseNpgsqlConnectionString(loadConnectionString());
}

function loadConnectionString(): string {
  const fromEnv =
    process.env.NUMAISH_CONNECTION_STRING?.trim() ||
    process.env.ConnectionStrings__DefaultConnection?.trim();
  if (fromEnv) {
    return fromEnv;
  }

  const secretsPath = path.join(
    os.homedir(),
    '.microsoft',
    'usersecrets',
    userSecretsId,
    'secrets.json',
  );
  const fromSecrets = readJsonValue(secretsPath, 'ConnectionStrings:DefaultConnection');
  if (fromSecrets) {
    return fromSecrets;
  }

  const fromDotEnv = readDotEnvValue(path.join(repoRoot, '.env'), 'ConnectionStrings__DefaultConnection');
  if (fromDotEnv) {
    return fromDotEnv;
  }

  throw new Error(
    'No Postgres connection string found. Set NUMAISH_CONNECTION_STRING, or add ConnectionStrings:DefaultConnection to user secrets.',
  );
}

function readJsonValue(filePath: string, key: string): string | undefined {
  if (!fs.existsSync(filePath)) {
    return undefined;
  }

  const raw = fs.readFileSync(filePath, 'utf8').replace(/^\uFEFF/, '');
  const parsed = JSON.parse(raw) as Record<string, unknown>;
  const value = parsed[key];
  return typeof value === 'string' && value.trim() ? value.trim() : undefined;
}

function readDotEnvValue(filePath: string, key: string): string | undefined {
  if (!fs.existsSync(filePath)) {
    return undefined;
  }

  for (const line of fs.readFileSync(filePath, 'utf8').split(/\r?\n/)) {
    const trimmed = line.trim();
    if (!trimmed || trimmed.startsWith('#')) {
      continue;
    }
    const separator = trimmed.indexOf('=');
    if (separator === -1) {
      continue;
    }
    if (trimmed.slice(0, separator).trim() !== key) {
      continue;
    }
    return trimmed.slice(separator + 1).trim();
  }

  return undefined;
}

function parseNpgsqlConnectionString(connectionString: string): ClientConfig {
  const values = new Map<string, string>();
  for (const part of connectionString.split(';')) {
    const separator = part.indexOf('=');
    if (separator === -1) {
      continue;
    }
    const key = part.slice(0, separator).trim().toLowerCase();
    const value = part.slice(separator + 1).trim();
    if (key) {
      values.set(key, value);
    }
  }

  const host = values.get('host') ?? values.get('server');
  const database = values.get('database');
  const user = values.get('username') ?? values.get('user id') ?? values.get('userid');
  const password = values.get('password');
  const port = Number(values.get('port') ?? '5432');

  if (!host || !database || !user || password === undefined) {
    throw new Error('The Numaish connection string is missing host, database, username, or password.');
  }

  return { host, port, database, user, password };
}
