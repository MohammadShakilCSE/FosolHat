import type { Schema } from "@fosolhat/api-client";
import { useSyncExternalStore } from "react";
import { fetchClient, queryClient } from "../api";
import { getSession } from "../auth/session";
import { getErrorMessage } from "../common/errors";

type HarvestGrade = Schema<"HarvestGrade">;

/**
 * A weighing saved on the phone because there was no connection. It is sent later with the same id, so the API
 * records it only once even if an earlier attempt did reach the server.
 */
export interface PendingWeighing {
  id: string;
  allocationId: string;
  quantity: number;
  grade: HarvestGrade;
  replacesHarvestLogId: string | null;
  note: string | null;
  /** When the agent pressed Save (ISO text). */
  savedAt: string;
  /** Set when the API refused it (e.g. the allocation was deleted): sending again won't help, the agent decides. */
  error: string | null;
}

// One list per user, so weighings saved by one agent are never sent with another agent's login on the same phone.
function storageKey(): string | null {
  const session = getSession();
  return session === null ? null : `fosolhat.field.pendingWeighings.${session.user.id}`;
}

const listeners = new Set<() => void>();
let cachedKey: string | null = null;
let cachedList: PendingWeighing[] = [];

function readList(): PendingWeighing[] {
  const key = storageKey();
  // useSyncExternalStore needs the same array back until something changes, so the parsed list is kept.
  if (key === cachedKey) {
    return cachedList;
  }

  cachedKey = key;
  cachedList = [];
  if (key !== null) {
    try {
      cachedList = JSON.parse(localStorage.getItem(key) ?? "[]") as PendingWeighing[];
    } catch {
      cachedList = [];
    }
  }
  return cachedList;
}

function writeList(list: PendingWeighing[]): void {
  const key = storageKey();
  if (key === null) {
    return;
  }

  localStorage.setItem(key, JSON.stringify(list));
  cachedKey = key;
  cachedList = list;
  for (const listener of listeners) {
    listener();
  }
}

/** Saves a weighing on the phone, to be sent when the connection is back. */
export function addPendingWeighing(weighing: PendingWeighing): void {
  writeList([...readList(), weighing]);
}

/** Forgets a weighing that wasn't sent (the agent pressed Discard). */
export function discardPendingWeighing(id: string): void {
  writeList(readList().filter((w) => w.id !== id));
}

/** The weighings waiting on this phone; the component re-renders when the list changes. */
export function usePendingWeighings(): PendingWeighing[] {
  return useSyncExternalStore(
    (listener) => {
      listeners.add(listener);
      return () => listeners.delete(listener);
    },
    readList,
  );
}

// Only one send at a time: the "online" event, the timer and the "Send now" button can fire together.
let sendInProgress: Promise<void> | null = null;

/**
 * Sends the waiting weighings, oldest first. Stops at the first network failure (still offline) and tries again later.
 * A weighing the API refuses gets its error message and stays in the list until the agent discards it.
 */
export function sendPendingWeighings(): Promise<void> {
  if (sendInProgress === null) {
    sendInProgress = sendAll().finally(() => {
      sendInProgress = null;
    });
  }
  return sendInProgress;
}

async function sendAll(): Promise<void> {
  let sentAny = false;

  for (const weighing of readList()) {
    if (weighing.error !== null) {
      continue;
    }

    let error: unknown;
    try {
      const result = await fetchClient.POST("/field/allocations/{allocationId}/harvest-logs", {
        params: { path: { allocationId: weighing.allocationId } },
        body: {
          id: weighing.id,
          quantity: weighing.quantity,
          grade: weighing.grade,
          replacesHarvestLogId: weighing.replacesHarvestLogId,
          note: weighing.note,
        },
      });
      error = result.error;
    } catch {
      // No connection yet: keep this one and the rest for the next try.
      break;
    }

    if (error === undefined) {
      sentAny = true;
      writeList(readList().filter((w) => w.id !== weighing.id));
    } else {
      writeList(readList().map((w) => (w.id === weighing.id ? { ...w, error: getErrorMessage(error) } : w)));
    }
  }

  if (sentAny) {
    await queryClient.invalidateQueries({ queryKey: ["get", "/field/allocations"] });
  }
}

/** True when a request failed because the server couldn't be reached (not because the API said no). */
export function isNetworkError(error: unknown): boolean {
  // fetch throws a TypeError when there is no connection; API errors arrive as ProblemDetails objects.
  return error instanceof Error;
}
