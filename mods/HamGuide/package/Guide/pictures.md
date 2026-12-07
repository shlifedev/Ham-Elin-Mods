# Pictures and links

## Picture files

A PNG or JPG in the mod's folder shows as it is. A picture wider than the page is scaled down to fit.

![The Workshop picture of Ham Auto](images/screenshot.jpg)

## Size

Write `![description|200](file)` to set the width.

![A PNG picture, 200 wide|200](images/figure.png)

## Game icons

`icon:` and the id of an item or a character bring in the game's own picture. With the pointer over an icon, its name, kind and description from the game show.

![Gene (gene)](icon:gene)

![Brain cell (gene_brain)](icon:gene_brain)

![Rune (rune), 96 wide|96](icon:rune)

![Cat (cat)](icon:cat "A title in quotes is added under the card.")

## Pictures inside a paragraph

A game icon in the middle of a sentence stands between the words. Put a gene ![](icon:gene) in a companion, and change how it fights with a brain cell ![](icon:gene_brain). Point at the icons.

| Item | Description |
|---|---|
| ![](icon:potion) Potion | Inside a table, the icon stands on the line of the text too. |
| ![](icon:rune) Rune | The pointer over it shows its information. |

Text can carry the information too: with `icon:` as the address of a link, such as [gene](icon:gene), the same card shows over the text.

A picture file does not stand between words; it shows under the paragraph. ![A small picture|120](images/figure.png "A picture file with a title shows it under the pointer too.")

## A missing picture

![A file that is not there](images/nothing.png)

## Links

A link in the text, such as [Elin on Steam](https://store.steampowered.com/app/2135150/), opens the browser. An address such as <https://ylvapedia.wiki> works too. The pointer over a web link shows its address.

A title in quotes after the address shows under the pointer: [Elin wiki](https://elin.wiki.gg "Opens the Elin wiki in the browser").

A `#page` link, such as [to the lists page](#lists), opens another page of this guide.

A `mod:<package id>/<page>` link opens the guide of another mod: [the overview of Ham Guide](mod:HamGuide/overview) · [a mod that is not installed](mod:HamNoSuchMod/intro). A link to a mod that is not installed is gray, and the pointer over it says so.

## Rules

Above the rule

---

Below the rule

***
