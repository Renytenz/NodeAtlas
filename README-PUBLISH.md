# Publishing NodeAtlas as a Dalamud repository

The repository is live at <https://github.com/Renytenz/NodeAtlas> and the plugin is installed
through Dalamud's custom repository feature, so this document is now mostly about **shipping
updates**.

Your installed copy is **1.0.0.0**. Dalamud only offers an update when `AssemblyVersion` in the
manifest rises, which is why the icon release is **1.0.1.0**.

---

## Publishing version 1.0.1.0 (the icon release)

Everything is already built. Three uploads, all in the browser:

### 1. Upload the icon (new file, one time)

1. Open <https://github.com/Renytenz/NodeAtlas>
2. **Add file** -> **Upload files**
3. Drag in `repo\icon.png`
4. **Commit changes** (to `main`)

It must stay at the repository root, because the manifest points at:

```
https://raw.githubusercontent.com/Renytenz/NodeAtlas/main/icon.png
```

### 2. Upload the updated manifest

Same screen: **Add file** -> **Upload files**, drag in `repo\pluginmaster.json`, commit. GitHub
overwrites the existing file because the name is identical.

### 3. Create the release Dalamud downloads from

1. **Releases** -> **Create a new release**
2. **Choose a tag**: `v1.0.1.0` -> *Create new tag on publish*
3. **Release title**: `NodeAtlas 1.0.1.0`
4. Drag `repo\NodeAtlas.zip` into the **Attach binaries** box
5. **Publish release**

The asset name must stay exactly **`NodeAtlas.zip`**, because the manifest points at:

```
https://github.com/Renytenz/NodeAtlas/releases/latest/download/NodeAtlas.zip
```

### 4. Update in game

`/xlplugins` -> **Installed Plugins** -> NodeAtlas should show an update (or use the refresh
button). After updating, the icon appears in the list.

---

## Publishing any future version

1. Bump the version in `NodeAtlas\NodeAtlas.csproj` - all three fields:

   ```xml
   <Version>1.0.2.0</Version>
   <AssemblyVersion>1.0.2.0</AssemblyVersion>
   <FileVersion>1.0.2.0</FileVersion>
   ```

2. Build, package and re-stamp the manifest in one step:

   ```powershell
   powershell -File .\publish.ps1 -Owner Renytenz -Changelog "What changed"
   ```

   That script rebuilds, zips `NodeAtlas.dll` + `NodeAtlas.json` + `NodeAtlas.deps.json` +
   `icon.png`, writes the new version and timestamp into `repo\pluginmaster.json`, and points the
   download links at `Renytenz/NodeAtlas`.

3. Upload the regenerated `repo\pluginmaster.json` (overwrite it).
4. Create a new release with the new tag and attach the new `repo\NodeAtlas.zip`.

The icon only needs uploading once; `publish.ps1` keeps it inside every zip from now on.

---

## How the custom repository works

- Dalamud fetches `pluginmaster.json` from the URL you added in
  *Settings -> Experimental -> Custom Plugin Repositories*.
- Each entry names an `InternalName` (stable id), an `AssemblyVersion`, and
  `DownloadLinkInstall` / `DownloadLinkUpdate` URLs.
- On update checks Dalamud compares `AssemblyVersion` against what is installed. **Same version =
  no update offered**, which is the single most common reason an update "does not appear".
- `DalamudApiLevel` must match the running Dalamud build. The packaging step fills it in
  automatically (currently 15); if Dalamud bumps its API level, rebuild.

---

## Troubleshooting

| Symptom | Cause |
| --- | --- |
| Repository will not add | The raw URL must end in `.json` and the repo must be public |
| Plugin list empty after adding | `pluginmaster.json` is not valid JSON, or not on the `main` branch |
| Install fails with a download error | No release yet, or the asset is not named exactly `NodeAtlas.zip` |
| Update never appears | `AssemblyVersion` was not increased in both the csproj and the release |
| Icon missing | `icon.png` not at the repository root, or `IconUrl` not in the manifest |
| Plugin reports an API level mismatch | Rebuild against the current Dalamud and republish |
