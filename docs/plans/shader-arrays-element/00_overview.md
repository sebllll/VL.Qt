# Shader nodes: uniform arrays and `@element` (#29)

Package plan of issue #29: uniform arrays (`float weights[8];`) become spread pins, and a `sampler2D` with `@element` becomes an element pin. Task list and status: the checklist of the pull request.

## Contract

### Wire

- `SET_UNIFORMS` and the uniform entries of a SHADER link in `SET_EFFECT_CHAIN` accept a `LIST` value (`u16 elemType, u16 0, u32 count`, elements back to back, as for QML properties).
- Element types of a uniform list: `F32`, `I32`, `BOOL` (one byte each), `VEC2`, `VEC3`, `VEC4`, `COLOR` (straight alpha, QtNative premultiplies), `MAT4` (16 f32 row-major, as a single `MAT4`). `MAT4` is a list element only in uniforms: QML property lists still refuse it.
- At most `ListValueMaxCount` elements, as for every list.

### QtNative

- A list goes only to an array member whose element GLSL type fits the element type (the same rules as for a single value, `accepts`). A list for a member that is no array, or a single value for an array member, is an error at the node ("uniform 'w' is an array of 8 float, use a spread" and the reverse). Arrays of arrays and sampler arrays stay unsupported.
- Element `i` is written at `offset + i * arrayStride` of the reflection (std140: 16 bytes per scalar or vector, 64 per `mat4`). Elements past the array length are ignored, missing ones are 0. No message for a length that differs: a spread in a patch changes its length.

### C#

- `ICommandSink`/`CommandWriter`: `UniformListF32(name, elementType, ReadOnlySpan<float>)` (1, 2, 3, 4, 4 or 16 floats per element for F32, Vec2, Vec3, Vec4, Color, Mat4), `UniformListI32(name, ReadOnlySpan<int>)`, `UniformListBool(name, ReadOnlySpan<bool>)`; they mirror `QmlPropertyList*`.
- `Uniform`: `ValueType = List`, the element wire type in `ElementType`, the spread in `Items`. Factories `Uniform.Array(name, Spread<T>)` for float, int, bool, Vector2, Vector3, Vector4, Color4, Matrix.
- Nodes `Float`, `Int`, `Bool`, `Vector2`, `Vector3`, `Vector4`, `Color`, `Matrix` in category `Qt.Elements.Shaders.Uniform.Spread` (name, values), `Advanced` like the single-value nodes.
- `ShaderPin.ArrayLength` (0 = no array): the pin is a `Spread<T>` of the element type, default the empty spread. `@default` on an array is ignored with a warning; `@min`/`@max` apply per element.
- `ShaderPinType.Element`: a `sampler2D` annotated `@element` gets an `Element` pin (`IElement`, sent as `Uniform.FromTexture`, a hidden child of the ShaderEffect; a `Group` is rendered over its frame) instead of an `Image` pin. Its `… Sampler` pin stays. `UniformAnnotation.IsElement` carries the annotation; `@element` on a uniform that is not a `sampler2D` is ignored with a warning.

## Task cut

| # | Task | Layer | Files | Model |
|---|------|-------|-------|-------|
| 1 | Interface: wire docs, sink methods with writer and tests, `Uniform` factories, `ShaderPin.ArrayLength`, `ShaderPinType.Element`, `UniformAnnotation.IsElement` | C# + headers | `Wire/`, `protocol.h`, `Elements/Shaders/Uniform.cs`, `Shaders/ShaderPin*.cs`, `Shaders/UniformAnnotation.cs`, test sinks | Opus |
| 2 | QtNative: list entries in uniforms and chain links, std140 writes, messages, SmokeTest | Native | `wire.h`, `scene/commands.cpp`, `effects/` | Sonnet |
| 3 | Uniform route: `UniformWriter`/`EffectChainWriter` write lists, `Uniform.Spread` nodes, snapshot | C# | `Reconciliation/`, `Nodes/Shaders/` | Sonnet |
| 4 | Shader nodes: array pins | C# | `Shaders/` | Sonnet |
| 5 | Shader nodes: `@element` pins | C# | `Shaders/` | Sonnet |
| 6 | Docs, example shaders, help patch | Docs | `docs/effects-and-shaders.md`, help | Sonnet |
| 7 | Verifier: `tools/build.ps1 -Test` and the checks of AGENTS.md | – | – | Sonnet |
