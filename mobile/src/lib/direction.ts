import AsyncStorage from '@react-native-async-storage/async-storage'
import { reloadAppAsync } from 'expo'
import { I18nManager, Platform } from 'react-native'

const RELOADED_FOR = 'coldstore.directionReload'

/**
 * Makes the whole screen (rows, headers, back arrow, text alignment) run right-to-left for Urdu.
 * React Native reads the direction once at start, so a change needs the app to reload; that is done here, once.
 * If a device refuses the direction, the app carries on in the old one instead of reloading for ever.
 */
export async function applyDirection(rtl: boolean): Promise<void> {
  if (Platform.OS === 'web') {
    document.documentElement.dir = rtl ? 'rtl' : 'ltr'
    return
  }
  // allowRTL(false) also keeps English left-to-right on a phone whose own language is Urdu.
  I18nManager.allowRTL(rtl)
  I18nManager.forceRTL(rtl)
  if (I18nManager.getConstants().isRTL === rtl) {
    await AsyncStorage.removeItem(RELOADED_FOR)
    return
  }
  const wanted = rtl ? 'rtl' : 'ltr'
  if ((await AsyncStorage.getItem(RELOADED_FOR)) === wanted) return
  await AsyncStorage.setItem(RELOADED_FOR, wanted)
  await reloadAppAsync('Language direction changed')
}
