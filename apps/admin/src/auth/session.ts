import { useSyncExternalStore } from "react";
import type { Schema } from "@fosolhat/api-client";

/** The logged-in user and their tokens, as returned by /auth/login, /auth/password/set and /auth/refresh. */
export type Session = Schema<"AuthTokensDto">;

// Kept in localStorage so a page reload keeps you logged in.
// NOTE: anything in localStorage can be read by scripts on this page. That's acceptable for an internal
// admin app without third-party scripts; never add analytics or ad scripts to it.
const storageKey = "fosolhat.admin.session";

const listeners = new Set<() => void>();
let currentSession: Session | null = readFromStorage();

function readFromStorage(): Session | null {
  const text = localStorage.getItem(storageKey);
  if (text === null) {
    return null;
  }

  try {
    return JSON.parse(text) as Session;
  } catch {
    return null;
  }
}

export function getSession(): Session | null {
  return currentSession;
}

export function saveSession(session: Session | null): void {
  currentSession = session;

  if (session === null) {
    localStorage.removeItem(storageKey);
  } else {
    localStorage.setItem(storageKey, JSON.stringify(session));
  }

  // Tell every component using useSession() to re-render.
  for (const listener of listeners) {
    listener();
  }
}

function subscribe(listener: () => void): () => void {
  listeners.add(listener);
  return () => listeners.delete(listener);
}

/** The current session in a React component. Re-renders on login and logout. */
export function useSession(): Session | null {
  return useSyncExternalStore(subscribe, getSession);
}

/** Roles allowed into the admin pages (/admin). Hub agents and drivers use the field pages (/field); buyers the website. */
export function isTeamMember(session: Session | null): boolean {
  return session !== null && (session.user.role === "Admin" || session.user.role === "Ops");
}

export function isAdmin(session: Session | null): boolean {
  return session !== null && session.user.role === "Admin";
}
/** Hub agents weigh harvests and register farmers in the field pages (/field). */
export function isHubAgent(session: Session | null): boolean {
  return session !== null && session.user.role === "HubAgent";
}

/** Drivers pick up packed deliveries and hand them over in the field pages (/field). */
export function isDriver(session: Session | null): boolean {
  return session !== null && session.user.role === "Driver";
}

/** Roles allowed into the field pages (/field). */
export function isFieldUser(session: Session | null): boolean {
  return isHubAgent(session) || isDriver(session);
}
