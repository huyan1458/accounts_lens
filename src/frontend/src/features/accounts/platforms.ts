const labels = new Map(
  Object.entries({
    google: 'Google',
    github: 'GitHub',
    chatgpt: 'ChatGPT',
    microsoft: 'Microsoft',
    apple: 'Apple',
    claude: 'Claude',
  }),
)
export const presets = [...labels.keys()]
export function platformName(code: string) {
  return labels.get(code) ?? code
}
export const logos = new Map(
  Object.entries({
    google: 'google-color',
    github: 'github',
    chatgpt: 'openai',
    microsoft: 'microsoft-color',
    apple: 'apple',
    claude: 'claude-color',
  }),
)
