import type { Schema } from "@fosolhat/api-client";

type OrganizationType = Schema<"OrganizationType">;

/** Every organization type. Must match the backend (Domain/Identity/OrganizationType.cs). */
export const organizationTypes: OrganizationType[] = ["Restaurant", "Shop", "Household"];
