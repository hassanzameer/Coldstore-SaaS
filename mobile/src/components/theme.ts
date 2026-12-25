import { useColorScheme } from 'react-native'

// The web app's colours (web/src/index.css), so both look like one product.
const light = {
  bg: '#eef4fd', surface: '#ffffff', text: '#101828', muted: '#5b6678', border: '#dfe6f0', primary: '#1d5fd1', onPrimary: '#ffffff', danger: '#b42318',
  blue: '#1d5fd1', blueSoft: '#e3edff', orange: '#c4320a', orangeSoft: '#ffeadb', violet: '#6938ef', violetSoft: '#ece5ff', teal: '#0e7090', tealSoft: '#d9f3f7',
}
const dark: typeof light = {
  bg: '#0c111d', surface: '#161b26', text: '#f5f5f6', muted: '#9aa3b2', border: '#262c3a', primary: '#5b8def', onPrimary: '#0b1520', danger: '#f97066',
  blue: '#8db4ff', blueSoft: '#18233a', orange: '#f38744', orangeSoft: '#2b1a10', violet: '#b692f6', violetSoft: '#241a3d', teal: '#22ccee', tealSoft: '#0d2630',
}

export type Theme = typeof light
export const useTheme = (): Theme => (useColorScheme() === 'dark' ? dark : light)
