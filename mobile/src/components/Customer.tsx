import { Pressable, StyleSheet, View } from 'react-native'
import type { Customer } from '../lib/types'
import { useI18n } from '../lib/i18n'
import type { useCustomers } from '../lib/useCustomers'
import { Text } from './Text'
import { useTheme } from './theme'
import { Fact, IconInput, Label } from './ui'

/** Round badge with the customer's initials; its colour stays the same for the same customer. */
export function Avatar({ name, code }: { name: string; code: string }) {
  const t = useTheme()
  const tints = [[t.blueSoft, t.blue], [t.violetSoft, t.violet], [t.tealSoft, t.teal], [t.orangeSoft, t.orange]]
  const [bg, fg] = tints[[...code].reduce((sum, ch) => sum + ch.charCodeAt(0), 0) % tints.length]
  const initials = name.trim().split(/\s+/).slice(0, 2).map((w) => [...w][0] ?? '').join('').toUpperCase()
  return (
    <View accessibilityElementsHidden importantForAccessibility="no-hide-descendants" style={[styles.avatar, { backgroundColor: bg }]}>
      <Text style={{ color: fg, fontWeight: '700', fontSize: 16 }}>{initials}</Text>
    </View>
  )
}

/** The phone number is wrapped in left-to-right marks, or Urdu screens would show its groups of digits in reverse. */
export function CustomerRow({ customer: c, details }: { customer: Customer; details?: boolean }) {
  const t = useTheme()
  const { tr } = useI18n()
  return (
    <View style={styles.row}>
      <Avatar name={c.name} code={c.code} />
      <View style={{ flex: 1, gap: 2 }}>
        <Text style={{ color: t.text, fontSize: 16, fontWeight: '600' }}>{c.name} <Text style={{ color: t.muted, fontWeight: '400' }}>{c.code}</Text></Text>
        {details && c.fatherName && <Text style={{ color: t.muted }}>{tr('s/o {name}', { name: c.fatherName })}</Text>}
        {(c.village || (details && c.phone)) && (
          <View style={styles.facts}>
            {c.village && <Fact icon="pin">{c.village}</Fact>}
            {details && c.phone && <Fact icon="phone">{`\u2066${c.phone}\u2069`}</Fact>}
          </View>
        )}
      </View>
    </View>
  )
}

/** Choose the customer for a pass: search, then tap a name; tap "Change" to choose again. */
export function CustomerField({ value, onChange, search, onSearch, results }: {
  value: Customer | null; onChange: (c: Customer | null) => void; search: string; onSearch: (s: string) => void; results: ReturnType<typeof useCustomers>
}) {
  const t = useTheme()
  const { tr } = useI18n()
  return (
    <>
      <Label icon="customers">{tr('Customer')}</Label>
      {value ? (
        <Pressable accessibilityRole="button" onPress={() => onChange(null)} style={styles.row}>
          <View style={{ flex: 1 }}><CustomerRow customer={value} /></View>
          <Text style={{ color: t.primary }}>{tr('Change')}</Text>
        </Pressable>
      ) : (
        <>
          <IconInput icon="search" accessibilityLabel="Customer search" placeholder={tr('Type name, code or village')} value={search} onChangeText={onSearch} />
          {search.trim().length >= 2 && results.items.slice(0, 6).map((c) => (
            <Pressable key={c.id} accessibilityRole="button" onPress={() => onChange(c)} style={[styles.option, { borderColor: t.border }]}>
              <CustomerRow customer={c} />
            </Pressable>
          ))}
        </>
      )}
    </>
  )
}

const styles = StyleSheet.create({
  avatar: { width: 44, height: 44, borderRadius: 22, alignItems: 'center', justifyContent: 'center' },
  row: { flexDirection: 'row', alignItems: 'center', gap: 12 },
  facts: { flexDirection: 'row', flexWrap: 'wrap', columnGap: 14, rowGap: 2 },
  option: { paddingVertical: 10, borderBottomWidth: 1 },
})
