# Strings, serialization, logging and I/O

## Text, identifiers and serialization

- Choose comparison semantics explicitly. Use ordinal or ordinal-ignore-case comparisons for protocol tokens and engine identifiers when specified; do not change culture-sensitive player-facing text. Avoid allocating ToLower/ToUpper solely to compare. Filesystem path semantics remain platform-specific.
- Keep UTF-8 data in bytes when the surrounding format and sink are UTF-8. Evaluate u8 literals, byte-span parsing/formatting, and Utf8.TryWrite or TryFormat before transcoding; preserve encoding, culture, escaping and validation requirements.
- Prefer Span.Split and cached SearchValues for repeated suitable searches without temporary substrings or per-call search tables; compare construction cost for infrequent operations.
- Prefer generated JSON metadata and reuse JsonSerializerOptions with equivalent settings. Verify serialization behavior, actual fast-path eligibility, and AOT support rather than assuming code generation always improves speed. Do not change escaping or disable converters just to obtain a fast path.
- GeneratedRegex can avoid runtime compilation for known patterns where needed. Preserve options, timeout and globalization semantics.
- Prefer BinaryPrimitives, BitOperations, numeric helpers and existing hex conversion APIs over manual bit tricks. Check byte order, overflow and exact behavior.
- If content fingerprinting becomes necessary, consider XXH3/XXH128 with a stable specified format and collision policy; verify exact deduplication by comparing content. Do not use noncryptographic hashes for security. Do not hash uninitialized padding. A new System.IO.Hashing package requires approval.

## Logging

- Use Skald.Logging for runtime diagnostics. Avoid formatting disabled messages, eager interpolation, boxing where avoidable, and unnecessary template parsing. Source-generated logging patterns and custom interpolated string handlers are candidates, not a requirement to depend on Microsoft logging.
- Measure the producer call with the actual level, message shape and contention. Capture native callback strings and other borrowed data during their valid lifetime. Deferred formatting must not observe mutable producer-owned values or expired memory.
- Buffer sink writes and batch output off producer threads. Ensure bounded behavior under slow sinks, explicit loss policies, flush on normal shutdown and visible failures. Do not sacrifice diagnostics silently for throughput.
- Console output cost and formatting allocations vary by runtime and sink; measure redirected and interactive cases if relevant. Do not put console/file work on the frame-critical path to improve the benchmark of another component.

## File access, buffers and compression

- Use standard .NET file APIs directly, as established in ADR 0002 and ADR 0009. Keep platform-specific storage location policy in application configuration or composition. Consider offset-based RandomAccess with File.OpenHandle for concurrent reads without a shared stream position. Preserve partial-read, EOF, error, cancellation and handle lifetime semantics.
- Avoid redundant copying when providing an in-memory stream. Check availability of .NET 11 memory-backed stream types and choose APIs with the needed ownership, mutability and seek behavior; do not assume all targets support a suggested type.
- Consider span-based compression APIs when content or save formats require compression. For sustained workloads, compare reusable encoder/decoder instances with one-shot calls, including native context allocation, reset, concurrency and disposal.
- Zstandard, Brotli and Deflate are candidate technologies, not selected SKALD formats. Compare ratio, throughput, decode latency, memory, interoperability and corruption handling on representative assets. Do not add a codec or dependency solely because the original skill reports a synthetic speedup.
