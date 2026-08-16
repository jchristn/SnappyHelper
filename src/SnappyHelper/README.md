# SnappyHelper

Helper library for working with [Snappy](https://google.github.io/snappy/)-compressed data in .NET.

## Features

- Compress and decompress byte arrays using Snappy (via [Snappier](https://www.nuget.org/packages/Snappier)).
- Safe `TryCompress` / `TryDecompress` variants.
- Detect whether a buffer is Snappy-compressed.
- Extract length-delimited protobuf message chunks from a (compressed or raw) stream.
- Detect and process Apple iWork Archive (IWA) files.

## Installation

```bash
dotnet add package SnappyHelper
```

## Usage

```csharp
using SnappyHelper;

using SnappyWrapper snappy = new SnappyWrapper();

byte[] compressed = snappy.Compress(System.Text.Encoding.UTF8.GetBytes("hello world"));
bool isSnappy = snappy.IsSnappyCompressed(compressed); // true
byte[] original = snappy.Decompress(compressed);
```

## Target Frameworks

- net8.0
- net10.0

## License

MIT
