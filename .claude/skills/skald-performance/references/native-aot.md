# Native AOT and native interop

- Prefer build-time generation for known dependency graphs, serializers, regex and supported interop signatures when the selected API and feature set fit. Avoid dynamic type discovery or runtime code generation on AOT paths unless compatibility is established. A successful CoreCLR build is not an AOT check.
- Use LibraryImport for suitable native calls where generated marshalling is supported; DllImport and direct function pointers may still be appropriate. Check calling conventions, blittability, ownership, marshalling, native exceptions/callbacks, pointer validity and target ABI. Native interop may require unsafe; do not introduce unsafe globally.
- Keep third-party binding types and platform-specific operations inside their integration projects. Benchmark boundary crossings and copies only where they are a measured cost; batch native work where behavior and lifetime allow it.
- Choose explicit publish target and feature baseline. Compare Native AOT optimization preferences such as Speed and Size where supported; measure binary size, startup, steady-state latency and memory.
- Host-native ISA settings can be useful for local experiments but can produce binaries that fail on other machines. For distributed builds use an approved target baseline and tested dispatch/fallback behavior. Do not introduce a required AVX or ARM extension based only on the development CPU.
- Verify exact ILC options against the current SDK and republish for each experiment. JIT/tiered-PGO switches do not control already ahead-of-time compiled code.
- Generated generic specializations may grow binary size; measure representative instantiations, instruction-cache effects and link/publish output.
- Invariant globalization is a product behavior decision, not a generic AOT optimization. Preserve locale handling unless the owner agrees to a defined restriction.
- Report untested architectures, ISA paths, trimming/AOT warnings and native dependencies explicitly. Do not claim AOT compatibility from absence of reflection in a single method.
