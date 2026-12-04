import { Redirect, Stack } from 'expo-router'
import { ActivityIndicator, View } from 'react-native'
import { useAuth } from '../../lib/auth'

/** Everything in (app) requires a signed-in user. */
export default function AppLayout() {
  const { ready, user } = useAuth()
  if (!ready)
    return (
      <View style={{ flex: 1, alignItems: 'center', justifyContent: 'center' }}>
        <ActivityIndicator />
      </View>
    )
  if (!user) return <Redirect href="/login" />
  return <Stack />
}
