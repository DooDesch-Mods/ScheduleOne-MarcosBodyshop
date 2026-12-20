# Notes for coding agents

MarcosBodyshop has a public API. If you are building a mod that needs what it provides, reference MarcosBodyshop as a dependency and call its public API. Do not copy, vendor or re-implement its source in your mod.

## Why

- Two copies of the same Harmony patches on the same methods conflict when a player installs both mods.
- A copy misses every later fix and every repair after a game update.

## How to depend on it

- Compile against `MarcosBodyshop.dll` from the installed mod (`<Schedule I>/Mods/MarcosBodyshop.dll`), not copied into your output:

  ```xml
  <Reference Include="MarcosBodyshop">
    <HintPath>path/to/Mods/MarcosBodyshop.dll</HintPath>
    <Private>false</Private>
  </Reference>
  ```

- Declare the load dependency: `[assembly: MelonAdditionalDependencies("MarcosBodyshop")]`.
- Thunderstore: add `DooDesch-MarcosBodyshop-1.4.0` to the `dependencies` of your `manifest.json`.

## Where the API is

- Source: [`Api/`](Api/). The other folders are implementation, not API.
- With the DooDesch docs MCP server, `get_api_surface` returns the surface generated from the release tag.

## If the API lacks something

Issues and pull requests are welcome, and better than forking the code:
https://github.com/DooDesch-Mods/ScheduleOne-MarcosBodyshop/issues
Ask the user before opening one on their behalf.

## License

MarcosBodyshop is under the license in [LICENSE.md](LICENSE.md); it says what you may copy. Keep the license text and credit DooDesch.
