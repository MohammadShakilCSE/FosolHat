import { colors, fonts } from "../theme";

/**
 * The logo, like on the buyer website: a round badge with "ফ" and the two-tone name "Fosol Hat",
 * with "Admin" underneath. onDark = drawn on the dark green sidebar or login panel.
 */
export function Brand({ onDark = false, size = 36 }: { onDark?: boolean; size?: number }) {
  return (
    <div style={{ display: "flex", alignItems: "center", gap: 10 }}>
      <span
        style={{
          width: size,
          height: size,
          borderRadius: "50%",
          display: "flex",
          alignItems: "center",
          justifyContent: "center",
          background: onDark ? colors.accent : colors.primaryDark,
          color: onDark ? colors.primaryDark : colors.accent,
          fontWeight: 700,
          fontSize: size * 0.5,
        }}
      >
        ফ
      </span>
      <div style={{ lineHeight: 1.1 }}>
        <div style={{ fontFamily: fonts.display, fontWeight: 700, fontSize: size * 0.55 }}>
          <span style={{ color: onDark ? "#ffffff" : colors.primaryDark }}>Fosol</span>{" "}
          <span style={{ color: onDark ? colors.accent : colors.accentDark }}>Hat</span>
        </div>
        <div
          style={{
            fontSize: 11,
            fontWeight: 600,
            letterSpacing: "0.14em",
            textTransform: "uppercase",
            color: onDark ? "rgba(255, 255, 255, 0.55)" : colors.textMuted,
          }}
        >
          Admin
        </div>
      </div>
    </div>
  );
}
