# Accessory variants

`pool.json` still controls item drops. After drawing a wearable, `variants.json`
optionally picks a weighted template, then a weighted appearance in that template.
The two weights are relative to their own lists and default to `1`. A template
with only one rollable appearance needs no second roll (e.g. a fixed rainbow).
Items absent from `variants.json` keep their existing appearance and base name.

Each item maps template keys to `weight` and an `appearances` object. Each
appearance needs a positive, item-unique `number`. Use `1` for the original look
so existing inventory and equipped accessories still match. When adding looks,
assign unused numbers; never renumber or reuse them. To retire a look from drops,
set its `weight` to `0` and keep the definition so owned copies remain wearable.

Templates and appearances can set `paints`, `visualKey`, or `image`. Appearance
values override template defaults. `image` is a PNG path relative to `items/`.
Paints accept a hex color or an array of hex colors for a gradient. Supported
vector paint channels:

| Visual key | Paint channels |
| --- | --- |
| `bow` | `left`, `right`, `knot`, `trim` |
| `headphones` | `band`, `left`, `right`, `trim` |
| `crown`, `rainbow_crown` | `fill`, `gem`, `trim` |

Template and appearance keys are only used in configuration. The player sees
the item name and, when it has multiple appearances, the `#number`.
