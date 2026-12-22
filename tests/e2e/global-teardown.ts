import { deleteE2EUsers } from './src/database';
import { Mailpit } from './src/mailpit';

export default async function globalTeardown(): Promise<void> {
  const mailpit = new Mailpit();
  await mailpit.deleteE2EMessages();
  await deleteE2EUsers();
}
