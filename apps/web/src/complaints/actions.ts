"use server";

// Server action for the complaints page. It runs on the server, so it can read the httpOnly login cookie
// and send the complaint (with its photo) to the API for the logged-in buyer.
import { cookies } from "next/headers";
import { ACCESS_TOKEN_COOKIE } from "@/auth/cookies";
import { apiClient, bearer } from "@/lib/api";
import { getErrorCode } from "@/lib/apiErrors";

export interface ComplaintResult {
  /** null when it worked; otherwise a key in messages "Errors", e.g. "complaint.window_closed". */
  errorCode: string | null;
}

/**
 * Reports a problem with a delivered product. The form sends deliveryId, productId, reason, quantity, description
 * and an optional photo; they go to the API as multipart/form-data.
 */
export async function createComplaint(form: FormData): Promise<ComplaintResult> {
  const accessToken = (await cookies()).get(ACCESS_TOKEN_COOKIE)?.value;
  if (accessToken === undefined) {
    return { errorCode: "session_expired" };
  }

  // Build the form the API expects. An empty file input still sends a 0-byte file: leave it out.
  const body = new FormData();
  for (const field of ["deliveryId", "productId", "reason", "quantity", "description"]) {
    body.append(field, String(form.get(field) ?? ""));
  }
  const photo = form.get("photo");
  if (photo instanceof File && photo.size > 0) {
    body.append("photo", photo);
  }

  try {
    const { error, response } = await apiClient.POST("/complaints", {
      // The generated type describes the fields one by one; what we really send is the FormData built above.
      body: {} as never,
      bodySerializer: () => body,
      headers: bearer(accessToken),
    });

    if (error) {
      return { errorCode: getErrorCode(response.status, error) };
    }

    return { errorCode: null };
  } catch {
    return { errorCode: "network" };
  }
}
