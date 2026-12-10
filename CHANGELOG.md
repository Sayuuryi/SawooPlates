# Changelog

## [Unreleased]

## [1.0.6.0]

### Applying portraits
- After a new pose loads, the plugin checks that the animation didn't start over (which turns the character away from the camera) and applies again if it did; head and eye directions are checked too

### Recent
- One entry per player: a newer portrait of someone replaces the older one (Settings → Recent, on by default)
- Players not seen for 7 days leave Recent; 1, 3, 7, 14, 30 days or never in Settings → Recent
- A player is recognized by name and world when a portrait screen doesn't give the content id, so the same person from a plate and from a party list is one entry
- A party or MVP portrait keeps the plate design last seen for that player

## [1.0.5.0]

### Poses
- A pose tied to a few jobs shows them next to its name (Recent, Presets, Share and the apply summary), and its tooltip says it needs a gear set of that job, since it shows that job's weapon

### Applying portraits
- A code with background, frame, accent or pose 0 (not in the code, common on ffxivcharacrad.xyz) leaves yours as it is; before, the frame and accent were set to "None", which the game refuses to save
- The parts list and the apply summary show those parts as "Not in this code"
- When the Portrait Editor doesn't open, a second way to open it is tried; after 4 seconds the Sawoo Plates window comes back with a message instead of staying hidden for 15
- After applying, the editor is checked; if it put its saved portrait back while loading, the portrait is applied again (up to 3 times)
- The "Applied" message shows only once the editor really has the portrait
- Choose parts waits for the menu bar instead of applying everything, and says so when the Portrait Editor tools are off
- Each step of applying is written to the Dalamud log

## [1.0.4.0]

### Portraits
- Applying a portrait no longer leads to "You have not fulfilled the requirements" on Save: parts the Portrait Editor doesn't offer for that gear set (locked, or a pose of another job) stay as they are
- Expressions are checked too; before, a locked expression was put in anyway
- The message after applying names the parts that were left out
- Before applying, a summary shows where it goes (gear set), what will be applied and what stays yours, with the reason: you don't have it, not for this job, or not in this portrait
- From the summary: Apply, Choose parts... or Cancel; a setting (also in the summary) shows it only when something stays yours
- Poses of one job are checked against the target gear set's job before applying
- The Apply button's tooltip shows the same summary

## [1.0.3.0]

### Portraits
- Next to every Apply portrait button, a ▾ menu lists your gear sets: the portrait goes to the one you pick instead of only your current gear set (the one your Adventurer Plate shows)

## [1.0.2.0]

### Plate codes
- Plate style codes keep every decoration: parts after an empty slot (plate frame, accent...) were lost when reading a code
- Copied plate style codes and JSON put each decoration in the slot of its type, so the site names them right
- Two plates with the same parts in a different order count as the same design

### Share
- New Preview tab: your plate now next to the same plate with the code, large, with your character in it
- Your plate and character are kept each time you open your own Adventurer Plate, for the preview
- Clipboard tab: buttons in two aligned rows, Read again next to the other actions instead of on its own
- The Clipboard tab lists the parts, camera and lighting; the picture moved to Preview

### Look
- Ivory theme is parchment instead of white, with darker text and accent
- Gear and portrait settings: the sub-option lines up with the option above it, and the Glamourer note sits under the option it's about
- Checkbox labels are centered on their box
- Recent: the clear button at the bottom isn't cut off any more, and the count lines up with the sort box
- Empty lists center their message in the space next to the list
- Theme swatches: the accent dot lines up with the theme name

## [1.0.1.0]

### Look
- The menu bar over the Portrait Editor uses the new style: dark panel with the theme's accent, and the button of an open tool lit in the accent
- Preset library, Advanced Edit, Advanced Import, alignment settings and their dialogs use the theme's colors
- Over game windows a light theme turns dark, so text stays readable over the game's art

## [1.0.0.0]

First stable release.

### Sharing (ffxivcharacrad.xyz)
- Reads plate style codes (CCTC) as well as portrait codes (HTPS), the summary text the site copies, and the JSON files from the site
- New Share page: what's on the clipboard with "Apply clipboard portrait", "Use clipboard plate style" and "Save as preset"; your own portrait and plate as codes or JSON; a folder for saved JSON files
- The Paste button in the Portrait Editor takes any of these too
- Share menu in Recent and Presets: copy the portrait code, plate style code or JSON, or save a JSON file
- On an Adventurer Plate: "Copy style", and on your own plate "Use clipboard style" when a plate design is on the clipboard
- JSON files have every value with its game name, the same layout the site reads
- `/splates share` opens the Share page
- Share has two tabs: Clipboard (what you copied, with the preview) and Export (your portrait, your plate, files)
- Plate and portrait pictures with your character, transparent around the plate: copy them (Ctrl+V on ffxivcharacrad.xyz) or save them as PNG, from Recent, Presets, your open plate and your Portrait Editor
- A code on the clipboard shows a preview on the Share page, like in Recent and Presets: the plate or portrait with its background, frame and accent, camera and lighting, and every part with whether you have it
- "Choose portrait parts..." and "Choose plate parts..." take only the parts you pick, such as just the background

### Look
- New window layout: pages on a sidebar, cards, and what's on the clipboard at the bottom of the sidebar
- 12 themes under Settings → Appearance; overlays on game windows use the theme's accent
- New icon

## [0.9.25.0]

### Plate design
- Use plate design now opens each drop-down in Edit Plate and clicks the entry like the mouse does, so the game takes the pick: Save turns on and the plate really changes
- A row only shows as picked once Edit Plate got it; before, the drop-down could show the new name without anything changing
- Invert Portrait Placement is flipped the same way

## [0.9.24.0]

### Plate design
- Use plate design picks each row in Edit Plate by itself and checks that the row shows it
- The list next to Edit Plate marks picked rows, and says which ones to pick yourself and why
- Invert Portrait Placement is set too

## [0.9.23.0]

### Plate design
- Use plate design (was Apply plate design) opens Edit Plate on your plate and shows a list next to it with what to pick in each row, marking parts you don't have
- Ctrl+click still lets you pick which parts to use; rows you leave out say "Keep yours"
- Closing Edit Plate closes the plate it opened and brings the Sawoo Plates window back
- It no longer says the design was applied; the game only takes picks made in its own menus

## [0.9.22.0]

### Plate design
- Apply plate design goes all the way to Edit Plate Design by itself: it opens your plate, clicks Edit and then Edit Plate Design
- If a step can't be found, it asks you to open Edit Plate Design and still applies when you do

### Overlays
- The Portrait Editor menu bar and the alignment guides stay behind other plugin windows too

## [0.9.21.0]

### Gear
- Clearer wording for the glamour dresser and armoire reminder

## [0.9.20.0]

### Plate design
- Apply plate design opens your Adventurer Plate and puts the design in as soon as you open Edit Plate Design there
- Closing the plate before that cancels it without changing anything

### Overlays
- The Portrait Editor menu bar and the buttons over game windows stay behind other plugin windows

## [0.9.19.0]

### Plate design
- Ctrl+click on Apply plate design opens a window to pick the parts, with a preview of what you picked
- Picked decorations replace only yours of the same kind; the rest of your plate stays as it is
- The portrait position can be picked or left as it is

## [0.9.18.0]

### Recent and Presets
- Apply plate design opens your Adventurer Plate and its design editor when they're closed, then applies
- The Sawoo Plates window steps aside while an editor it opened is in use, and comes back when that editor closes

## [0.9.17.0]

### Recent and Presets
- Apply to my portrait opens the Portrait Editor for your current gearset when it's closed, then applies

### Overlays
- Buttons over the party and MVP portrait screens show again in duties and PvP; HUD elements no longer hide them

## [0.9.16.0]

### Gear
- Your glamour dresser and armoire are remembered per character, so owned gear is known even when they aren't open
- The lists update by themselves whenever you open the dresser or armoire
- A short reminder after logging in until both have been opened once

## [0.9.15.0]

### Recent and Presets
- Owned counts show for every group again
- More room and a divider between Portrait, Plate and Gear
- Presets saved from Recent keep their gear and dyes

## [0.9.14.0]

### Recent and Presets
- The plate has its own row at a fixed size, with camera and lighting next to it
- Portrait, Plate and Gear are listed below the plate, side by side when there's room

## [0.9.13.0]

### Recent and Presets
- The plate and its parts are always side by side
- Portrait, Plate and Gear sit next to each other when the window is wide, so there's less scrolling

## [0.9.12.0]

### Recent and Presets
- The plate keeps a fixed size; resizing the window only widens or narrows the parts list next to it
- The window opens wider, so the plate and its parts fit side by side

## [0.9.11.0]

### Recent and Presets
- The plate and its parts sit side by side, so everything is visible without scrolling
- The plate keeps a comfortable size instead of growing with the window
- Narrow windows stack them instead

## [0.9.10.0]

### Fixes
- Portraits no longer flicker or go blank while resizing the window

## [0.9.9.0]

### Recent and Presets
- Right-click a plate or preset for its actions: apply, save, copy, remove or delete
- One "Empty Recent" button with a confirmation instead of two trash icons
- What you're missing is shown under the buttons; hover it to see the list with icons
- Plate previews use the full width of the window
- Owned counts sit at the right of each section
- Presets with a plate design count its parts too
- The tag for presets saved from Recent is now "Saved"

### Settings
- Clearer gear warning texts; the Glamourer note is one line and only shows when Glamourer is on

## [0.9.8.0]

### Presets
- Portraits keep their real background (it showed a flat colour before); open a plate again to refresh an older one
- "Missing" counts only portrait and plate parts; gear you don't have is listed separately
- Camera and lighting labels are no longer cut off

### Settings
- Fewer, clearer settings: keep portraits in Recent, show buttons, Recent size, Portrait Editor menu bar and the gear warning
- Removed automatic gearset re-equip and automatic portrait updates

### Backups
- Settings, presets and Recent are backed up at every start and before importing presets (last 10 kept, in the Backups folder)
- Importing never changes or deletes anything on either side

## [0.9.7.0]

### Presets
- Plate previews show every part in full, nothing is cut at the edges
- Missing parts name the exact quest or duty that unlocks them
- Right-click a part or item to open it on Garland Tools
- Wider previews for borders and frames in the tooltips

## [0.9.6.0]

### Presets
- The apply buttons list the parts you don't have, with icons
- Applying with missing parts asks first
- Ctrl+click on "Apply plate design" lets you pick which parts to apply

### Fixes
- Unlock status no longer flickers in the list tooltips

## [0.9.5.0]

### Presets
- "Apply to my portrait" applies right away; hold Ctrl while clicking to choose which parts to apply
- "Apply plate design" works while Edit Plate Design is open

## [0.9.4.0]

### Presets
- Presets with a plate design show the whole Adventurer Plate: backing, base, borders, frames, accent and the portrait in its place

## [0.9.3.0]

### Lists
- Select several entries with Ctrl+click, or a range with Shift+click, and delete them together
- Deleting needs Ctrl+click, so nothing is removed by a stray click

### Presets
- Saving the same portrait and plate design twice reuses the existing preset

## [0.9.2.0]

### Recent
- Plates you open are kept in Recent again by default; you can turn this off in Settings

## [0.9.1.0]

### UI
- Buttons shown over game windows have a dark background, so they're easy to read on any plate
- They hide while another game window is in front of them

## [0.9.0.0]

### Fixes
- The plugin failed to load in 0.7.0.0 and 0.8.0.0

### Presets
- Presets can keep a plate design as well as the portrait
- "Apply plate design" fills in your own plate's design editor; parts you haven't unlocked are skipped and you confirm with the game's Save button

### Commands
- `/splates` opens the window, `/splates config` opens the settings

## [0.8.0.0]

### Presets
- Offers once to import presets you already have on this PC, with a button in Settings for later

### Fixes
- A failed start now cleans up after itself, so the next load or update isn't affected

## [0.7.0.0]

### UI
- Reworked main window: cleaner lists with icons, a clear action bar, and empty screens that say what to do
- Each portrait lists its background, frame, accent, pose and expression with a check or cross for whether you have it
- Hover an item to see a larger preview, details and how to unlock it
- Camera and lighting numbers moved into a collapsed section
- Settings grouped into sections
- About tab lists the commands

### Presets
- Edit a preset's name and tags from the Presets tab, and add new tags there
- Presets show which parts you haven't unlocked yet

## [0.6.1.0]

### Fixes
- A portrait image could fail to save when two saves of the same image overlapped

## [0.6.0.0]

### Portrait Editor
- Menu bar above the Portrait Editor: Reset, Copy and Paste preset codes, Advanced Import, Advanced Edit, Save as Preset, Preset Browser, Alignment Tool
- Advanced Edit: camera yaw, pitch, distance and position, zoom, rotation, eye and head direction, animation timestamp
- Alignment grid with line count and colour settings

### Presets
- Preset Browser with thumbnails and tags; copy the preset code or the portrait image
- Presets tab in the main window with tag filter and search

### Gear
- Notice when your gear no longer matches your portrait, with options to re-equip the gear set or update the portrait
