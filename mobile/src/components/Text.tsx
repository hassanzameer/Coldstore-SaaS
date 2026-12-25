import { I18nManager, Text as NativeText, TextInput as NativeTextInput, type TextInputProps, type TextProps } from 'react-native'

/**
 * Text that always starts at the leading edge: left in English, right in Urdu (React Native swaps 'left' in a
 * right-to-left layout). Without it an English name on an Urdu screen would sit on the wrong side.
 */
export function Text({ style, ...props }: TextProps) {
  return <NativeText {...props} style={[{ textAlign: 'left' }, style]} />
}

/** Input whose text and hint start at the leading edge. React Native does not swap 'left' for inputs, so pick the side. */
export function TextInput({ style, ...props }: TextInputProps) {
  return <NativeTextInput {...props} style={[{ textAlign: I18nManager.getConstants().isRTL ? 'right' : 'left' }, style]} />
}
