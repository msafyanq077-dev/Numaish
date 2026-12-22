import { e2eEmailPattern, mailpitApi } from './config';

interface MailAddress {
  Name?: string;
  Address?: string;
}

interface MailSummary {
  ID: string;
  Subject?: string;
  Created?: string;
  To?: MailAddress[];
}

interface MailListResponse {
  messages?: MailSummary[];
  total?: number;
}

interface MailMessage extends MailSummary {
  HTML?: string;
  Text?: string;
}

const CONFIRM_PATH = '/account/confirm-email';
const RESET_PATH = '/account/reset-password';

export class Mailpit {
  constructor(private readonly apiBase = mailpitApi) {}

  async waitForConfirmationLink(email: string, timeoutMs = 25_000): Promise<string> {
    return this.waitForLink(email, CONFIRM_PATH, timeoutMs);
  }

  async waitForResetLink(email: string, timeoutMs = 25_000): Promise<string> {
    return this.waitForLink(email, RESET_PATH, timeoutMs);
  }

  async deleteMessagesFor(email: string): Promise<void> {
    assertE2EEmail(email);
    const messages = await this.listAll();
    const matches = messages.filter((message) => isOnlyToAddress(message, email));
    await this.deleteMessages(matches);
  }

  async deleteE2EMessages(): Promise<void> {
    const messages = await this.listAll();
    const matches = messages.filter((message) => {
      const recipients = recipientAddresses(message);
      return recipients.length > 0 && recipients.every((address) => e2eEmailPattern.test(address));
    });
    await this.deleteMessages(matches);
  }

  private async waitForLink(email: string, pathFragment: string, timeoutMs: number): Promise<string> {
    assertE2EEmail(email);
    const deadline = Date.now() + timeoutMs;
    let lastSeen = 0;

    while (Date.now() < deadline) {
      const messages = (await this.listAll())
        .filter((message) => isOnlyToAddress(message, email))
        .sort(newestFirst);

      lastSeen = messages.length;
      for (const summary of messages) {
        const full = await this.getMessage(summary.ID);
        const link = extractLink(`${full.HTML ?? ''}\n${full.Text ?? ''}`, pathFragment);
        if (link) {
          return link;
        }
      }

      await delay(400);
    }

    throw new Error(
      `No Mailpit message for ${email} contained ${pathFragment} after ${timeoutMs}ms (${lastSeen} matching message(s)).`,
    );
  }

  private async listAll(): Promise<MailSummary[]> {
    const messages: MailSummary[] = [];
    const limit = 50;

    for (let start = 0; start < 5_000; start += limit) {
      const response = await fetch(`${this.apiBase}/messages?start=${start}&limit=${limit}`);
      if (!response.ok) {
        throw new Error(`Mailpit list failed with HTTP ${response.status}.`);
      }

      const body = (await response.json()) as MailListResponse;
      const batch = body.messages ?? [];
      messages.push(...batch);
      if (batch.length < limit) {
        break;
      }
    }

    return messages;
  }

  private async getMessage(id: string): Promise<MailMessage> {
    const response = await fetch(`${this.apiBase}/message/${encodeURIComponent(id)}`);
    if (!response.ok) {
      throw new Error(`Mailpit message ${id} failed with HTTP ${response.status}.`);
    }
    return (await response.json()) as MailMessage;
  }

  private async deleteMessages(messages: MailSummary[]): Promise<void> {
    const ids = messages.map((m) => m.ID).filter(Boolean);
    if (ids.length === 0) {
      return;
    }
    const response = await fetch(`${this.apiBase}/messages`, {
      method: 'DELETE',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ IDs: ids }),
    });
    if (!response.ok && response.status !== 404) {
      throw new Error(`Mailpit delete failed with HTTP ${response.status}.`);
    }
  }
}

function assertE2EEmail(email: string): void {
  if (!e2eEmailPattern.test(email)) {
    throw new Error(`Refusing to read or delete mail for a non-e2e address: ${email}`);
  }
}

function recipientAddresses(message: MailSummary): string[] {
  return (message.To ?? [])
    .map((recipient) => recipient.Address?.trim() ?? '')
    .filter((address) => address.length > 0);
}

function isOnlyToAddress(message: MailSummary, email: string): boolean {
  const recipients = recipientAddresses(message);
  return recipients.length > 0 && recipients.every((address) => address.toLowerCase() === email.toLowerCase());
}

function newestFirst(left: MailSummary, right: MailSummary): number {
  return Date.parse(right.Created ?? '') - Date.parse(left.Created ?? '');
}

function extractLink(raw: string, pathFragment: string): string | null {
  const decoded = decodeHtml(raw);
  const escaped = pathFragment.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
  const match = decoded.match(new RegExp(`https?:\\/\\/[^\\s"'<>]+${escaped}\\?[^\\s"'<>]*`, 'i'));
  return match ? match[0] : null;
}

function decodeHtml(value: string): string {
  return value
    .replace(/&amp;/g, '&')
    .replace(/&quot;/g, '"')
    .replace(/&#39;|&apos;/g, "'")
    .replace(/&lt;/g, '<')
    .replace(/&gt;/g, '>');
}

function delay(ms: number): Promise<void> {
  return new Promise((resolve) => setTimeout(resolve, ms));
}

export const mailPaths = { CONFIRM_PATH, RESET_PATH };
