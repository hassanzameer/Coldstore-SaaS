import AsyncStorage from '@react-native-async-storage/async-storage'
import NetInfo from '@react-native-community/netinfo'
import * as Crypto from 'expo-crypto'
import { createContext, useCallback, useContext, useEffect, useMemo, useRef, useState, type ReactNode } from 'react'
import { Alert, AppState } from 'react-native'
import { Outbox, type OutboxItem, type SyncedItem } from './outbox'
import { sendOutboxItem } from './sender'
import { useAuth } from '../lib/auth'
import { useI18n } from '../lib/i18n'

const outbox = new Outbox(AsyncStorage, () => Crypto.randomUUID())

interface SyncState {
  items: OutboxItem[]
  /** Entries the server accepted recently, newest first, with their server numbers. */
  synced: SyncedItem[]
  online: boolean
  syncing: boolean
  /** The server refused the session; queued entries wait until the user signs in again. */
  needsSignIn: boolean
  retry: (id: string) => Promise<void>
  /** Queue a write. It is attempted immediately when online and kept until the server accepts or rejects it. */
  enqueue: (input: Pick<OutboxItem, 'method' | 'path' | 'body' | 'label'>) => Promise<OutboxItem>
  flush: () => Promise<void>
  discard: (id: string) => Promise<void>
}

const SyncContext = createContext<SyncState | null>(null)

export function SyncProvider({ children }: { children: ReactNode }) {
  const [items, setItems] = useState<OutboxItem[]>([])
  const [synced, setSynced] = useState<SyncedItem[]>([])
  const [needsSignIn, setNeedsSignIn] = useState(false)
  const [online, setOnline] = useState(true)
  const [syncing, setSyncing] = useState(false)
  const { tr } = useI18n()
  const alerted = useRef(new Set<string>())

  const refresh = useCallback(async () => {
    setItems(await outbox.list())
    setSynced(await outbox.history())
  }, [])

  const flush = useCallback(async () => {
    setSyncing(true)
    try {
      const report = await outbox.flush(sendOutboxItem)
      setNeedsSignIn(report.needsSignIn)
      const fresh = report.conflicts.filter((c) => !alerted.current.has(c.id))
      fresh.forEach((c) => alerted.current.add(c.id))
      if (fresh.length > 0) {
        const c = fresh[0]
        Alert.alert(
          tr('Entry not accepted'),
          `${c.label}\n\n${c.error ?? tr('The server rejected this entry.')}${fresh.length > 1 ? `\n\n${tr('(+{n} more)', { n: fresh.length - 1 })}` : ''}`,
          [{ text: tr('Review later') }],
        )
      }
    } finally {
      setSyncing(false)
      await refresh()
    }
  }, [refresh, tr])

  const enqueue = useCallback<SyncState['enqueue']>(
    async (input) => {
      const item = await outbox.enqueue(input)
      await refresh()
      flush()
      return item
    },
    [flush, refresh],
  )

  const discard = useCallback(async (id: string) => {
    await outbox.discard(id)
    await refresh()
  }, [refresh])

  // Signing in (again) sends whatever waited while the session had expired.
  const { user } = useAuth()
  useEffect(() => {
    if (user) flush()
  }, [user, flush])

  useEffect(() => {
    refresh()
    // Flush whenever connectivity returns or the app comes back to the foreground.
    const unsubNet = NetInfo.addEventListener((s) => {
      const isOnline = !!s.isConnected && s.isInternetReachable !== false
      setOnline(isOnline)
      if (isOnline) flush()
    })
    const sub = AppState.addEventListener('change', (state) => state === 'active' && flush())
    return () => {
      unsubNet()
      sub.remove()
    }
  }, [flush, refresh])

  const retry = useCallback(async (id: string) => {
    await outbox.retry(id)
    await refresh()
    flush()
  }, [flush, refresh])

  const value = useMemo(() => ({ items, synced, online, syncing, needsSignIn, enqueue, flush, discard, retry }),
    [items, synced, online, syncing, needsSignIn, enqueue, flush, discard, retry])
  return <SyncContext.Provider value={value}>{children}</SyncContext.Provider>
}

export function useSync() {
  const ctx = useContext(SyncContext)
  if (!ctx) throw new Error('useSync must be used inside SyncProvider')
  return ctx
}
