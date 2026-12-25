import { beforeEach, describe, expect, it, jest } from '@jest/globals'
jest.mock('@react-native-async-storage/async-storage', () => require('@react-native-async-storage/async-storage/jest/async-storage-mock'))
jest.mock('expo', () => ({ reloadAppAsync: jest.fn(async () => {}) }))
import AsyncStorage from '@react-native-async-storage/async-storage'
import { reloadAppAsync } from 'expo'
import { I18nManager } from 'react-native'
import { applyDirection } from './direction'

let isRTL = false
const force = jest.spyOn(I18nManager, 'forceRTL').mockImplementation(() => {})
const allow = jest.spyOn(I18nManager, 'allowRTL').mockImplementation(() => {})
jest.spyOn(I18nManager, 'getConstants').mockImplementation(() => ({ isRTL, doLeftAndRightSwapInRTL: true }))

describe('applyDirection', () => {
  beforeEach(async () => {
    jest.clearAllMocks()
    await AsyncStorage.clear()
    isRTL = false
  })

  it('switches to right-to-left and reloads once', async () => {
    await applyDirection(true)
    expect(allow).toHaveBeenCalledWith(true)
    expect(force).toHaveBeenCalledWith(true)
    expect(reloadAppAsync).toHaveBeenCalledTimes(1)
  })

  it('does not reload when the direction is already right', async () => {
    isRTL = true
    await applyDirection(true)
    expect(reloadAppAsync).not.toHaveBeenCalled()
  })

  it('does not reload again if the device keeps the old direction', async () => {
    await applyDirection(true)
    await applyDirection(true)
    expect(reloadAppAsync).toHaveBeenCalledTimes(1)
  })

  it('switches back to left-to-right for English, also on an Urdu phone', async () => {
    isRTL = true
    await applyDirection(false)
    expect(allow).toHaveBeenCalledWith(false)
    expect(force).toHaveBeenCalledWith(false)
    expect(reloadAppAsync).toHaveBeenCalledTimes(1)
  })
})
