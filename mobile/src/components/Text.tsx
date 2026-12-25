import { Text as NativeText, type TextProps } from 'react-native'

/**
 * Text that always starts at the leading edge: left in English, right in Urdu (React Native swaps 'left' in a
 * right-to-left layout). Without it an English name on an Urdu screen would sit on the wrong side.
 */
export function Text({ style, ...props }: TextProps) {
  return <NativeText {...props} style={[{ textAlign: 'left' }, style]} />
}
