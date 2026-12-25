import { Pressable, View } from 'react-native'
import { Text } from './Text'
import { useI18n, type Lang } from '../lib/i18n'
import { useTheme } from './theme'

/** English / اردو switch; each option is labelled in its own language. */
export function LanguageSwitch() {
  const { lang, setLang } = useI18n()
  const t = useTheme()
  const option = (value: Lang, label: string) => {
    const on = lang === value
    return (
      <Pressable key={value} accessibilityRole="button" accessibilityState={{ selected: on }} onPress={() => setLang(value)}
        style={{ paddingVertical: 8, paddingHorizontal: 14, backgroundColor: on ? t.primary : t.surface }}>
        <Text style={{ color: on ? t.onPrimary : t.text }}>{label}</Text>
      </Pressable>
    )
  }
  return (
    <View accessibilityLabel="Language / زبان" style={{ flexDirection: 'row', alignSelf: 'flex-end', borderWidth: 1, borderColor: t.border, borderRadius: 999, overflow: 'hidden' }}>
      {option('en', 'English')}
      {option('ur', 'اردو')}
    </View>
  )
}
