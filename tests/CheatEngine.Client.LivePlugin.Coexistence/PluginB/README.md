# CheatEngine.Client.LivePlugin.Coexistence.PluginB

**[Current Client documentation](https://cheatenginenet.github.io/docs/client/)**

Plugin B is one half of the opt-in two-plugin fixture described by the parent
[coexistence protocol](../README.md). It uses the public Client hosting and generated Lua-module path, with distinct
Lua globals and its own target observation, and must remain in its own complete build output directory. It is not a
unit test or evidence that a Cheat Engine loader isolates Plugin B from Plugin A.
