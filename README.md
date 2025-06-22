# MPClean - MP3 Metadata Cleaner

A command-line utility to clean MP3 metadata by removing specified strings from all metadata fields.

## Features

- **Automatically processes ALL metadata fields** - Uses reflection to iterate through every available string and string array property in the MP3 tag, including:
  - Standard fields: Title, Artist, Album, Album Artists, Composers, Genres, Comments
  - Extended fields: Subtitle, Copyright, Description, Grouping, Conductor
  - Specialized fields: MusicBrainz IDs, custom tags, and any other metadata fields present
- **Processes ID3v2 frames directly** - Also iterates through individual ID3v2 frames to handle metadata like:
  - TENC (Encoded By)
  - TPUB (Publisher/Published)
  - WOAR (Official artist/performer webpage - Author URL)
  - TXXX (User-defined text frames)
  - And any other text-based and URL frames
- Recursively processes all MP3 files in a directory and subdirectories
- Automatically trims whitespace after string removal
- Provides detailed progress feedback with warnings for any problematic fields
- Safe operation - only modifies files when changes are actually needed
- Handles both single-value (string) and multi-value (string array) metadata fields

## Usage

```bash
mpclean <path> <string_to_remove>
```

### Parameters

- `path`: Directory path containing MP3 files (processes subdirectories recursively)
- `string_to_remove`: The exact string to remove from all metadata fields

### Examples

```bash
# Remove unwanted promotional text from all MP3s in Music folder
mpclean "C:\Music" " - [Promotional Copy]"

# Clean up artist names with unwanted suffixes
mpclean "/home/user/music" " feat. Unknown Artist"

# Remove website URLs from metadata
mpclean ".\my-music" "www.example.com"
```

## Building from Source

```bash
dotnet restore
dotnet build
```

## Running

After building, you can run the application using:

```bash
dotnet run -- <path> <string_to_remove>
```

Or build and run the executable directly:

```bash
dotnet publish -c Release
./bin/Release/net8.0/mpclean <path> <string_to_remove>
```

## Safety Notes

- **Always backup your MP3 files before running this tool**
- The tool modifies files in-place
- Changes are permanent once applied
- Test with a small subset of files first