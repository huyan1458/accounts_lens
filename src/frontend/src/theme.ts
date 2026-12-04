import { theme } from 'antd'
import type { ThemeConfig } from 'antd'

/**
 * Restrained terminal palette: one accent, three status colours, neutral everything else.
 * Keep in sync with the custom properties declared at the top of App.css.
 */
export const palette = {
  bg: '#0a0d12',
  surface: '#10151c',
  raised: '#171e27',
  line: '#232c38',
  lineStrong: '#34414f',
  text: '#d7dee7',
  muted: '#9aa6b6',
  dim: '#7b899f',
  accent: '#4ade80',
  accentHover: '#6ee79b',
  accentActive: '#34c26b',
  accentInk: '#04130a',
  accentSoft: '#132a1d',
  warn: '#e5b84b',
  countdownWarning: '#ff9b52',
  error: '#ff7b72',
  info: '#79c0ff',
} as const

/** Commands, paths, data and short labels. */
export const mono =
  "ui-monospace, SFMono-Regular, 'SF Mono', Menlo, Monaco, Consolas, 'Liberation Mono', 'Courier New', 'PingFang SC', 'Hiragino Sans GB', 'Microsoft YaHei', monospace"

/** Long prose keeps a proportional face so it stays comfortable to read. */
export const sans =
  "Inter, -apple-system, BlinkMacSystemFont, 'PingFang SC', 'Hiragino Sans GB', 'Microsoft YaHei', sans-serif"

export const terminalTheme: ThemeConfig = {
  algorithm: theme.darkAlgorithm,
  token: {
    colorPrimary: palette.accent,
    colorPrimaryHover: palette.accentHover,
    colorPrimaryActive: palette.accentActive,
    colorPrimaryBg: palette.accentSoft,
    colorPrimaryBgHover: '#183626',
    colorPrimaryBorder: '#1f4a31',
    colorPrimaryBorderHover: palette.accent,
    colorPrimaryText: palette.accent,
    colorPrimaryTextHover: palette.accentHover,
    colorSuccess: palette.accent,
    colorInfo: palette.info,
    colorWarning: palette.warn,
    colorError: palette.error,
    colorLink: palette.accent,
    colorTextBase: palette.text,
    colorBgBase: palette.bg,
    colorBgContainer: palette.surface,
    colorBgElevated: palette.raised,
    colorBorder: palette.line,
    colorBorderSecondary: palette.line,
    colorFillSecondary: palette.raised,
    colorFillQuaternary: palette.surface,
    borderRadius: 3,
    controlHeight: 38,
    lineWidth: 1,
    fontFamily: mono,
    fontFamilyCode: mono,
    fontSize: 14,
  },
  components: {
    Button: {
      primaryColor: palette.accentInk,
      primaryShadow: 'none',
      defaultShadow: 'none',
      dangerShadow: 'none',
      defaultBg: palette.surface,
      defaultColor: palette.text,
      defaultBorderColor: palette.lineStrong,
      defaultHoverBg: palette.raised,
      defaultHoverBorderColor: palette.accent,
      defaultHoverColor: palette.accent,
      textTextColor: palette.muted,
      textTextHoverColor: palette.accent,
      textHoverBg: palette.raised,
      linkHoverBg: palette.raised,
      fontWeight: 500,
    },
    Input: {
      colorBgContainer: palette.bg,
      activeBg: palette.bg,
      hoverBg: palette.bg,
      addonBg: palette.surface,
      activeBorderColor: palette.accent,
      hoverBorderColor: palette.lineStrong,
      activeShadow: 'none',
    },
    Select: {
      colorBgContainer: palette.bg,
      colorBgElevated: palette.raised,
      optionSelectedBg: palette.accentSoft,
    },
    Segmented: {
      trackBg: palette.bg,
      trackPadding: 3,
      itemColor: palette.muted,
      itemHoverColor: palette.text,
      itemHoverBg: palette.raised,
      itemSelectedBg: palette.accentSoft,
      itemSelectedColor: palette.accent,
    },
    Table: {
      headerBg: palette.bg,
      headerColor: palette.dim,
      headerSplitColor: palette.line,
      borderColor: palette.line,
      rowHoverBg: palette.raised,
    },
    Modal: {
      contentBg: palette.surface,
      headerBg: palette.surface,
      footerBg: palette.surface,
      titleColor: palette.text,
    },
    Drawer: { colorBgElevated: palette.surface },
    Tabs: {
      inkBarColor: palette.accent,
      itemColor: palette.muted,
      itemHoverColor: palette.accent,
      itemSelectedColor: palette.accent,
    },
    Pagination: { itemBg: palette.surface, itemActiveBg: palette.accentSoft },
    Descriptions: {
      labelBg: palette.bg,
      labelColor: palette.dim,
      contentColor: palette.text,
      titleColor: palette.dim,
    },
    Tag: { defaultBg: palette.accentSoft, defaultColor: palette.accent },
    Skeleton: {
      gradientFromColor: palette.raised,
      gradientToColor: palette.line,
    },
    Alert: { borderRadius: 3 },
    Dropdown: { colorBgElevated: palette.raised },
    Tooltip: { colorBgSpotlight: palette.raised, colorTextLightSolid: palette.text },
  },
}
