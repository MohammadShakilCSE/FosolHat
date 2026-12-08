import type { ThemeConfig } from "antd";

/**
 * The Fosol Hat colours: the same palette as the buyer website (apps/web/src/app/globals.css),
 * so both apps look like one product. Change a colour here and every Ant Design component follows.
 */
export const colors = {
  primary: "#2e6b45",
  primaryHover: "#245636",
  primaryLight: "#e3eedf",
  primaryDark: "#1d3a29",
  primaryBright: "#5a9e6a",
  accent: "#d6b04a",
  accentLight: "#f5ecce",
  accentDark: "#9a7a22",
  background: "#f4f1e6",
  surface: "#fcfbf6",
  secondaryLight: "#f0ecdf",
  textPrimary: "#1d2a21",
  textSecondary: "#57615a",
  textMuted: "#959c90",
  border: "#e0dbc8",
  borderLight: "#ebe7d8",
  success: "#3f7d50",
  warning: "#c9962e",
  danger: "#b4473f",
  info: "#4f7c8a",
};

/** Body text and headings, also the same as the website. The font files are loaded in main.tsx. */
export const fonts = {
  body: "'DM Sans Variable', system-ui, -apple-system, 'Segoe UI', sans-serif",
  display: "'Playfair Display', Georgia, serif",
};

/** The Ant Design theme: general tokens first, then a few per-component tweaks. */
export const theme: ThemeConfig = {
  token: {
    colorPrimary: colors.primary,
    colorLink: colors.primary,
    colorSuccess: colors.success,
    colorWarning: colors.warning,
    colorError: colors.danger,
    colorInfo: colors.info,
    colorBgLayout: colors.background,
    colorBgContainer: colors.surface,
    colorBgElevated: colors.surface,
    colorBorder: colors.border,
    colorBorderSecondary: colors.borderLight,
    colorText: colors.textPrimary,
    colorTextSecondary: colors.textSecondary,
    colorTextTertiary: colors.textMuted,
    fontFamily: fonts.body,
    fontSize: 14,
    borderRadius: 10,
    borderRadiusLG: 16,
    controlHeight: 36,
  },
  components: {
    Layout: {
      siderBg: colors.primaryDark,
      headerBg: colors.surface,
      bodyBg: colors.background,
      headerPadding: "0 32px",
    },
    // The menu sits on the dark green sidebar: light text, the selected page in green with white text.
    Menu: {
      darkItemBg: colors.primaryDark,
      darkSubMenuItemBg: colors.primaryDark,
      darkItemColor: "rgba(255, 255, 255, 0.72)",
      darkItemHoverColor: "#ffffff",
      darkItemHoverBg: "rgba(255, 255, 255, 0.06)",
      darkItemSelectedBg: colors.primary,
      darkItemSelectedColor: "#ffffff",
      darkGroupTitleColor: colors.accent,
      itemBorderRadius: 10,
      itemMarginInline: 12,
      itemHeight: 42,
    },
    Table: {
      headerBg: colors.secondaryLight,
      headerColor: colors.textSecondary,
      headerSplitColor: "transparent",
      rowHoverBg: "#f6f4ec",
      borderColor: colors.borderLight,
      cellPaddingBlock: 14,
    },
    Button: {
      fontWeight: 600,
      primaryShadow: "none",
      defaultShadow: "none",
    },
    Card: {
      headerFontSize: 16,
    },
    Modal: {
      titleFontSize: 20,
    },
  },
};
