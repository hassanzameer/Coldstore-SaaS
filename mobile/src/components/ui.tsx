import type { ReactNode } from 'react'
import { ActivityIndicator, Pressable, StyleSheet, View, type TextInputProps } from 'react-native'
import { Icon, type IconName } from './Icon'
import { Picture } from './Picture'
import type { PictureName } from './pictures'
import { Text, TextInput } from './Text'
import { useTheme } from './theme'

export function Card({ children }: { children: ReactNode }) {
  const t = useTheme()
  return <View style={[styles.card, { backgroundColor: t.surface, borderColor: t.border }]}>{children}</View>
}

export function Button({ title, icon, busy, onPress, disabled, kind = 'primary' }: { title: string; icon?: IconName; busy?: boolean; onPress: () => void; disabled?: boolean; kind?: 'primary' | 'secondary' }) {
  const t = useTheme()
  const primary = kind === 'primary'
  return (
    <Pressable
      accessibilityRole="button"
      onPress={onPress}
      disabled={disabled}
      style={[styles.button, { backgroundColor: primary ? t.primary : t.surface, borderColor: primary ? t.primary : t.border, opacity: disabled ? 0.5 : 1 }]}
    >
      {busy && <ActivityIndicator color={primary ? t.onPrimary : t.primary} />}
      {icon && <Icon name={icon} color={primary ? t.onPrimary : t.primary} />}
      <Text style={{ flexShrink: 1, color: primary ? t.onPrimary : t.text, fontWeight: '600', fontSize: 16, textAlign: 'center' }}>{title}</Text>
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
  card: { borderWidth: 1, borderRadius: 16, padding: 16, gap: 6 },
  button: { flexDirection: 'row', gap: 8, borderWidth: 1, borderRadius: 12, paddingVertical: 14, paddingHorizontal: 16, alignItems: 'center', minHeight: 48, justifyContent: 'center' },
  bar: { height: 10, borderRadius: 999, borderWidth: 1, overflow: 'hidden' },
  iconText: { flexDirection: 'row', alignItems: 'center', gap: 6 },
  field: { flexDirection: 'row', alignItems: 'center', gap: 10, borderWidth: 1, borderRadius: 12, paddingHorizontal: 12, minHeight: 50 },
  chip: { flexDirection: 'row', alignItems: 'center', gap: 5, minHeight: 44, paddingVertical: 8, paddingHorizontal: 11, borderRadius: 999, borderWidth: 1 },
  empty: { alignItems: 'center', gap: 8, paddingVertical: 28 },
})

/** Icon in a soft round chip, as on the web dashboard cards. */
export function IconBadge({ name, color, background, size = 40 }: { name: IconName; color: string; background: string; size?: number }) {
  return (
    <View style={{ width: size, height: size, borderRadius: size / 2, alignItems: 'center', justifyContent: 'center', backgroundColor: background }}>
      <Icon name={name} size={size / 2} color={color} />
    </View>
  )
}

/** Field name with its icon. */
export function Label({ icon, children }: { icon: IconName; children: string }) {
  const t = useTheme()
  return (
    <View style={[styles.iconText, { marginTop: 6 }]}>
      <Icon name={icon} size={18} color={t.primary} />
      <Text style={{ color: t.text, fontWeight: '500' }}>{children}</Text>
    </View>
  )
}

/** Input with an icon inside its leading edge. */
export function IconInput({ icon, style, ...props }: TextInputProps & { icon: IconName }) {
  const t = useTheme()
  return (
    <View style={[styles.field, { borderColor: t.border, backgroundColor: t.surface }]}>
      <Icon name={icon} color={t.muted} />
      <TextInput placeholderTextColor={t.muted} {...props} style={[{ flex: 1, paddingVertical: 12, fontSize: 16, color: t.text }, style]} />
    </View>
  )
}

/** Small muted fact with its icon, e.g. a village or a phone number. */
export function Fact({ icon, children }: { icon: IconName; children: string }) {
  const t = useTheme()
  return (
    <View style={styles.iconText}>
      <Icon name={icon} size={15} color={t.muted} />
      <Text style={{ color: t.muted, flexShrink: 1 }}>{children}</Text>
    </View>
  )
}

/** What a list shows when it has nothing: a drawing and a line of text. */
export function Empty({ picture, text }: { picture: PictureName; text: string }) {
  const t = useTheme()
  return (
    <View style={styles.empty}>
      <Picture name={picture} width={150} height={115} />
      <Text style={{ color: t.muted, textAlign: 'center' }}>{text}</Text>
    </View>
  )
}

/** Single-choice row of pill buttons. */
export function Chips({ items, value, onChange }: { items: { id: string; label: string; icon?: IconName; picture?: PictureName }[]; value: string | null; onChange: (id: string) => void }) {
  const t = useTheme()
  return (
    <View style={{ flexDirection: 'row', flexWrap: 'wrap', gap: 8 }}>
      {items.map((i) => {
        const on = i.id === value
        return (
          <Pressable key={i.id} accessibilityRole="button" accessibilityState={{ selected: on }} onPress={() => onChange(i.id)}
            style={[styles.chip, { borderColor: on ? t.primary : t.border, backgroundColor: on ? t.primary : t.surface }]}>
            {i.picture && <View style={{ borderRadius: 14, backgroundColor: '#ffffff' }}><Picture name={i.picture} width={28} height={28} /></View>}
            {i.icon && <Icon name={i.icon} size={18} color={on ? t.onPrimary : t.primary} />}
            <Text style={{ color: on ? t.onPrimary : t.text }}>{i.label}</Text>
          </Pressable>
        )
      })}
    </View>
  )
}


/** Something to act on: red text with a warning icon. */
export function Notice({ icon = 'alert', children }: { icon?: IconName; children: string }) {
  const t = useTheme()
  return (
    <View style={styles.iconText}>
      <Icon name={icon} size={18} color={t.danger} />
      <Text style={{ color: t.danger, flexShrink: 1, fontWeight: '500' }}>{children}</Text>
    </View>
  )
}
