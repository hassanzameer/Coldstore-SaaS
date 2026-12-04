import { useColorScheme } from 'react-native'

const light = { bg: '#f5f7fa', surface: '#ffffff', text: '#17202a', muted: '#5b6672', border: '#dde3ea', primary: '#0b6bcb', onPrimary: '#ffffff', danger: '#b42318' }
const dark = { bg: '#0f1419', surface: '#18202a', text: '#e6edf3', muted: '#9aa6b2', border: '#2b3643', primary: '#4c9be8', onPrimary: '#0b1520', danger: '#f97066' }

export type Theme = typeof light
export const useTheme = (): Theme => (useColorScheme() === 'dark' ? dark : light)
