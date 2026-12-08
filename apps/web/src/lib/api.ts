import { createApiFetchClient } from "@fosolhat/api-client/fetch";

// The website talks to the API only from the server (pages, server actions, proxy.ts), never from the browser.
// So the tokens can stay in httpOnly cookies that scripts on the page can't read.
const apiUrl = process.env.API_URL ?? "http://localhost:5080";

export const apiClient = createApiFetchClient(apiUrl);

/** The header that sends the logged-in user's access token with a request. */
export function bearer(accessToken: string) {
  return { Authorization: `Bearer ${accessToken}` };
}
