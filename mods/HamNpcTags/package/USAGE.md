# Ham NPC Tags

Shows small role tags inside a dark translucent box beneath NPCs so you can find merchants, trainers, informers, mayors, healers, bankers, guild staff, maids and unique NPCs at a glance.

## Default behavior

- **Where tags appear**: Towns, sub-towns, your bases/tents and civilized zones (guilds, embassy, casino, workshops, etc.). Never shown on the world map or during conversations.
- **Who gets tagged**:
  - **Service & role NPCs**: All shopkeepers/merchants, trainers, mayors, secretaries, elders, informers, bankers, healers, appraisers, bartenders, innkeepers, chefs, slavers, animal tamers, guild masters/clerks/doormen, casino clerks, maids (including residents assigned as your base maid) and copy-shop NPCs.
  - **Unique NPCs**: Named story/world characters such as Loytel, Fiama, Ashland, Miral, Garokk, Kettle, Demitas, Farris, Nola, Nino and more.
  - Party members following you are hidden by default so they do not clutter the screen, and hostile enemies are never tagged.
- **Label text**:
  - Role NPCs show their localized role (e.g. Mayor, Informer, Blacksmith, Magic Shopkeeper).
  - Trainers show their skill specialty (e.g. Combat Trainer, Weapon Trainer, Fighters Guild Trainer), or simply Trainer when specialty display is turned off.
  - Named unique NPCs show their name together with their title (e.g. `Miral (Legendary Smith)`).

## Settings

Open **Esc menu -> Ham -> Ham Config -> NPC Tags**.

### Display
- **Show NPC tags**: Master toggle for all tags.
- **Show in**: Choose between **Towns, bases & civilized**, **Towns & civilized only**, or **Everywhere** (excluding the world map).
- **Tag format**: Choose between **Role (unique with name)**, **Role only**, or **Name and role**.
- **Show trainer specialty**: Show what each trainer teaches (e.g. Combat Trainer) instead of generic Trainer.

### Targets
- **Role NPCs (merchants, trainers, mayors, informers, etc.)**: Default on.
- **Unique NPCs**: Default on.
- **Guards**: Default off.
- **Party members**: Default off.
- **Citizens & residents**: Default off.

### Appearance
- **Font size**: 9 to 20 (default 12).
- **Background opacity (%)**: 20 to 95 (default 70).
- **Vertical offset (px)**: -30 to 40 (default 2). Larger values push tags lower beneath the character's feet.
- **Tint text by role**: Gently color-code trainers, merchants, officials/services and unique NPCs for quick scanning, or turn off for uniform white text.

### Hotkey
- **Toggle tags**: Optional hotkey (unset by default) to turn tags on and off during play.

## Compatibility and saves

- Ham NPC Tags writes nothing to save files and can be added or removed at any time.
- Uses Elin's own localization tables for NPC roles and names, and ships 12-language UI translations for settings and trainer specialties.
