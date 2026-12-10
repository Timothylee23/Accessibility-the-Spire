# Steam Workshop

Workshop item: https://steamcommunity.com/sharedfiles/filedetails/?id=3853698721

## Files

- `workshop.json`: title, description, visibility, change note
- `image.png`: preview image (under 1 MB). Redraw it with `make_preview.ps1`.
- `mod_id.txt`: the Workshop item id, so uploads update the same item
- `content/`: the packaged mod, rebuilt by `upload.ps1` (not in git)

## Uploading an update

1. Raise `version` in `AccessibilityPack/AccessibilityPack.json`, for example to `v0.1.1`.
2. Change `changeNote` in `workshop.json` to describe the update.
3. Close the game, make sure Steam is running, then run from the repository folder:

```
powershell -ExecutionPolicy Bypass -File workshop\upload.ps1
```

The script builds the mod, packages it into `content/` and runs ModUploader, which signs in through the Steam app (no password needed). If ModUploader is somewhere other than `C:\Users\there\sts2-mod-uploader`, add `-Uploader <path to ModUploader.exe>`.

## Visibility

The item was first uploaded as private. Change its visibility on the item's Workshop page. `workshop.json` has `"visibility": null`, so uploads keep whatever visibility the item has; set it to `"public"`, `"private"`, `"unlisted"` or `"friends_only"` only to change it from an upload.
