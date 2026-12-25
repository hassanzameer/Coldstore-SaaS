import type { ReactNode } from 'react'
import { Pressable, StyleSheet, View } from 'react-native'
import { Text } from './Text'
import { useTheme } from './theme'

export function Card({ children }: { children: ReactNode }) {
  const t = useTheme()
  return <View style={[styles.card, { backgroundColor: t.surface, borderColor: t.border }]}>{children}</View>
}

export function Button({ title, onPress, disabled, kind = 'primary' }: { title: string; onPress: () => void; disabled?: boolean; kind?: 'primary' | 'secondary' }) {
  const t = useTheme()
  const primary = kind === 'primary'
  return (
    <Pressable
      accessibilityRole="button"
      onPress={onPress}
      disabled={disabled}
      style={[styles.button, { backgroundColor: primary ? t.primary : t.surface, borderColor: primary ? t.primary : t.border, opacity: disabled ? 0.5 : 1 }]}
    >
      <Text style={{ color: primary ? t.onPrimary : t.text, fontWeight: '600', fontSize: 16, textAlign: 'center' }}>{title}</Text>
    </Pressable>
  )
}

export function Bar({ percent }: { percent: number | null }) {
  const t = useTheme()
  const p = Math.min(percent ?? 0, 100)
  const color = percent == null ? 'transparent' : percent >= 100 ? '#d14343' : percent >= 85 ? '#e0a100' : '#3b8fd9'
  return (
    <View style={[styles.bar, { backgroundColor: t.bg, borderColor: t.border }]}>
      <View style={{ width: `${p}%`, height: '100%', backgroundColor: color }} />
    </View>
  )
}

const styles = StyleSheet.create({
  card: { borderWidth: 1, borderRadius: 12, padding: 16, gap: 6 },
  button: { borderWidth: 1, borderRadius: 8, paddingVertical: 14, paddingHorizontal: 16, alignItems: 'center', minHeight: 48, justifyContent: 'center' },
  bar: { height: 10, borderRadius: 999, borderWidth: 1, overflow: 'hidden' },
})

/** Single-choice row of pill buttons. */
export function Chips({ items, value, onChange }: { items: { id: string; label: string }[]; value: string | null; onChange: (id: string) => void }) {
  const t = useTheme()
  return (
    <View style={{ flexDirection: 'row', flexWrap: 'wrap', gap: 8 }}>
      {items.map((i) => {
        const on = i.id === value
        return (
          <Pressable key={i.id} accessibilityRole="button" accessibilityState={{ selected: on }} onPress={() => onChange(i.id)}
            style={{ paddingVertical: 10, paddingHorizontal: 14, borderRadius: 999, borderWidth: 1, borderColor: on ? t.primary : t.border, backgroundColor: on ? t.primary : t.surface }}>
            <Text style={{ color: on ? t.onPrimary : t.text }}>{i.label}</Text>
          </Pressable>
        )
      })}
    </View>
  )
}
