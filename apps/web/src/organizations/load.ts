import type { Schema } from "@fosolhat/api-client/fetch";
import { apiClient, bearer } from "@/lib/api";

type Organization = Schema<"OrganizationDto">;

export type MyOrganization =
  | { kind: "found"; organization: Organization }
  /** Logged in as a buyer, but no business or household set up yet. */
  | { kind: "none" }
  /** The token was rejected: log in again. */
  | { kind: "loggedOut" }
  /** A team account (Ops, Admin): they don't order. */
  | { kind: "notABuyer" }
  | { kind: "error" };

/** The logged-in buyer's organization (server only: it needs the access token from the cookie). */
export async function loadMyOrganization(accessToken: string): Promise<MyOrganization> {
  try {
    const { data, response } = await apiClient.GET("/organizations/mine", { headers: bearer(accessToken) });

    if (data !== undefined) {
      return { kind: "found", organization: data };
    }
    if (response.status === 404) {
      return { kind: "none" };
    }
    if (response.status === 401) {
      return { kind: "loggedOut" };
    }
    if (response.status === 403) {
      return { kind: "notABuyer" };
    }
    return { kind: "error" };
  } catch {
    return { kind: "error" };
  }
}

type MyInvitation = Schema<"MyInvitationDto">;

/** Invitations waiting for the logged-in user's phone number. Empty when they can't be loaded: the page still works. */
export async function loadMyInvitations(accessToken: string): Promise<MyInvitation[]> {
  try {
    const { data } = await apiClient.GET("/organizations/invitations", { headers: bearer(accessToken) });
    return data ?? [];
  } catch {
    return [];
  }
}
