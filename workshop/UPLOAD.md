# Uploading to the Steam Workshop

## 1. Install SteamCMD (once)

1. Download https://steamcdn-a.akamaihd.net/client/installer/steamcmd.zip (Valve's official link).
2. Extract it to `C:\steamcmd`, so the file `C:\steamcmd\steamcmd.exe` exists.
3. Run `C:\steamcmd\steamcmd.exe` once. It updates itself, then shows `Steam>`. Type `quit`.

## 2. Add a preview image

Save a square picture as `workshop\preview.png`. It must be under 1 MB; 512x512 or 1024x1024 works well. A screenshot of the Accessibility tab is a good choice.

## 3. Upload

Close the game, then in PowerShell, from the repository folder:

```
powershell -ExecutionPolicy Bypass -File workshop\upload.ps1
```

Type your Steam username. SteamCMD then asks for your password and Steam Guard code. When it finishes it prints `Success` and the item's id.

## 4. Check the item, then make it public

The item starts **Private** (`"visibility" "2"` in `item.vdf`), so only you can see it.

1. In Steam, open Slay the Spire 2's Workshop page, then Browse > Your Files.
2. If Steam asks you to accept the Workshop legal agreement, accept it. Items stay hidden until you do.
3. Subscribe to your own item.
4. Rename the local copy in the game's `mods` folder, for example to `AccessibilityPack.off`. If the game finds the mod both locally and on the Workshop, it disables the Workshop copy.
5. Start the game and check the mod loads. Then rename the local copy back.
6. On the item's page, change Visibility to Public.

## Uploading an update

1. Raise `version` in `AccessibilityPack\AccessibilityPack.json`, for example to `v0.1.1`.
2. Change `changenote` in `item.vdf` to describe the update.
3. Run `upload.ps1` again. After the first upload, `item.vdf` holds the item's id in `publishedfileid`, so the script updates the same item instead of making a new one.

## Visibility values in item.vdf

0 = Public, 1 = Friends only, 2 = Private, 3 = Unlisted
