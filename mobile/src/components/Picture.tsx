import { View } from 'react-native'
import { SvgXml } from 'react-native-svg'
import { pictures, type PictureName } from './pictures'

/** A coloured drawing, cut at the top if its box is shorter than the drawing. Always beside words that say the same thing, so screen readers skip it. */
export function Picture({ name, width, height }: { name: PictureName; width: number | `${number}%`; height: number | `${number}%` }) {
  return (
    <View accessibilityElementsHidden importantForAccessibility="no-hide-descendants" style={{ width, height }}>
      <SvgXml xml={pictures[name]} width="100%" height="100%" preserveAspectRatio="xMidYMax slice" />
    </View>
  )
}
