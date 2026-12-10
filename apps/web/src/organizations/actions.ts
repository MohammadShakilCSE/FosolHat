"use server";

// Server actions for the organization page. They run on the server, so they can read the httpOnly login cookie.
import type { Schema } from "@fosolhat/api-client/fetch";
import { cookies } from "next/headers";
import { ACCESS_TOKEN_COOKIE } from "@/auth/cookies";
import { apiClient, bearer } from "@/lib/api";
import { getErrorCode } from "@/lib/apiErrors";
import { toEnglishDigits } from "@/lib/digits";

type Organization = Schema<"OrganizationDto">;
type SaveOrganizationRequest = Schema<"SaveOrganizationRequest">;

export interface OrganizationResult {
  /** The organization after the change, or null when it failed. */
  organization: Organization | null;
  /** null when it worked; otherwise a key in messages "Errors". */
  errorCode: string | null;
}

/** Creates the buyer's business or household, with them as owner. */
export async function createOrganization(values: SaveOrganizationRequest): Promise<OrganizationResult> {
  const accessToken = (await cookies()).get(ACCESS_TOKEN_COOKIE)?.value;
  if (accessToken === undefined) {
    return { organization: null, errorCode: "session_expired" };
  }

  try {
    const { data, error, response } = await apiClient.POST("/organizations", {
      body: cleaned(values),
      headers: bearer(accessToken),
    });
    if (data === undefined) {
      return { organization: null, errorCode: getErrorCode(response.status, error) };
    }
    return { organization: data, errorCode: null };
  } catch {
    return { organization: null, errorCode: "network" };
  }
}

/** Changes the details. Owner only. */
export async function updateOrganization(values: SaveOrganizationRequest): Promise<OrganizationResult> {
  const accessToken = (await cookies()).get(ACCESS_TOKEN_COOKIE)?.value;
  if (accessToken === undefined) {
    return { organization: null, errorCode: "session_expired" };
  }

  try {
    const { data, error, response } = await apiClient.PUT("/organizations/mine", {
      body: cleaned(values),
      headers: bearer(accessToken),
    });
    if (data === undefined) {
      return { organization: null, errorCode: getErrorCode(response.status, error) };
    }
    return { organization: data, errorCode: null };
  } catch {
    return { organization: null, errorCode: "network" };
  }
}

/** Invites a phone number to join as staff. They join only when they accept. Owner only. */
export async function inviteStaff(phoneNumber: string): Promise<OrganizationResult> {
  const accessToken = (await cookies()).get(ACCESS_TOKEN_COOKIE)?.value;
  if (accessToken === undefined) {
    return { organization: null, errorCode: "session_expired" };
  }

  try {
    const { data, error, response } = await apiClient.POST("/organizations/mine/invitations", {
      body: { phoneNumber: toEnglishDigits(phoneNumber) },
      headers: bearer(accessToken),
    });
    if (data === undefined) {
      return { organization: null, errorCode: getErrorCode(response.status, error) };
    }
    return { organization: data, errorCode: null };
  } catch {
    return { organization: null, errorCode: "network" };
  }
}

/** Takes back an invitation nobody has answered yet. Owner only. */
export async function cancelInvitation(invitationId: string): Promise<OrganizationResult> {
  const accessToken = (await cookies()).get(ACCESS_TOKEN_COOKIE)?.value;
  if (accessToken === undefined) {
    return { organization: null, errorCode: "session_expired" };
  }

  try {
    const { data, error, response } = await apiClient.DELETE("/organizations/mine/invitations/{invitationId}", {
      params: { path: { invitationId } },
      headers: bearer(accessToken),
    });
    if (data === undefined) {
      return { organization: null, errorCode: getErrorCode(response.status, error) };
    }
    return { organization: data, errorCode: null };
  } catch {
    return { organization: null, errorCode: "network" };
  }
}

/** Joins the business that sent the invitation, as staff. */
export async function acceptInvitation(invitationId: string): Promise<OrganizationResult> {
  const accessToken = (await cookies()).get(ACCESS_TOKEN_COOKIE)?.value;
  if (accessToken === undefined) {
    return { organization: null, errorCode: "session_expired" };
  }

  try {
    const { data, error, response } = await apiClient.POST("/organizations/invitations/{invitationId}/accept", {
      params: { path: { invitationId } },
      headers: bearer(accessToken),
    });
    if (data === undefined) {
      return { organization: null, errorCode: getErrorCode(response.status, error) };
    }
    return { organization: data, errorCode: null };
  } catch {
    return { organization: null, errorCode: "network" };
  }
}

/** Says no to an invitation. Returns an error code, or null when it worked. */
export async function declineInvitation(invitationId: string): Promise<string | null> {
  const accessToken = (await cookies()).get(ACCESS_TOKEN_COOKIE)?.value;
  if (accessToken === undefined) {
    return "session_expired";
  }

  try {
    const { error, response } = await apiClient.POST("/organizations/invitations/{invitationId}/decline", {
      params: { path: { invitationId } },
      headers: bearer(accessToken),
    });
    return response.ok ? null : getErrorCode(response.status, error);
  } catch {
    return "network";
  }
}

/** Staff leave the business. Returns an error code, or null when it worked. */
export async function leaveOrganization(): Promise<string | null> {
  const accessToken = (await cookies()).get(ACCESS_TOKEN_COOKIE)?.value;
  if (accessToken === undefined) {
    return "session_expired";
  }

  try {
    const { error, response } = await apiClient.POST("/organizations/mine/leave", { headers: bearer(accessToken) });
    return response.ok ? null : getErrorCode(response.status, error);
  } catch {
    return "network";
  }
}

/** Removes a staff member. Owner only. */
export async function removeStaff(userId: string): Promise<OrganizationResult> {
  const accessToken = (await cookies()).get(ACCESS_TOKEN_COOKIE)?.value;
  if (accessToken === undefined) {
    return { organization: null, errorCode: "session_expired" };
  }

  try {
    const { data, error, response } = await apiClient.DELETE("/organizations/mine/members/{userId}", {
      params: { path: { userId } },
      headers: bearer(accessToken),
    });
    if (data === undefined) {
      return { organization: null, errorCode: getErrorCode(response.status, error) };
    }
    return { organization: data, errorCode: null };
  } catch {
    return { organization: null, errorCode: "network" };
  }
}

// Bangla digits in the phone number become English ones; spaces around the texts are dropped.
function cleaned(values: SaveOrganizationRequest): SaveOrganizationRequest {
  return {
    name: values.name.trim(),
    type: values.type,
    contactPhone: toEnglishDigits(values.contactPhone),
    deliveryAddress: values.deliveryAddress.trim(),
    area: values.area.trim(),
  };
}
