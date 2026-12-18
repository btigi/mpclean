using System.Reflection;

namespace MPClean
{
    class Program
    {
        static void Main(string[] args)
        {
            bool blankComment = false;
            var positional = new List<string>();

            foreach (var arg in args)
            {
                if (arg == "--blank-comment")
                    blankComment = true;
                else
                    positional.Add(arg);
            }

            // Validate command line arguments
            if (positional.Count != 2)
            {
                Console.WriteLine("Usage: mpclean <path> <string_to_remove> [--blank-comment]");
                Console.WriteLine("  path: Directory path containing MP3 files");
                Console.WriteLine("  string_to_remove: String to remove from metadata");
                Console.WriteLine("  --blank-comment: Clear the comment field on every MP3");
                Environment.Exit(1);
            }

            string targetPath = positional[0];
            string stringToRemove = positional[1];

            // Validate path exists
            if (!Directory.Exists(targetPath))
            {
                Console.WriteLine($"Error: Directory '{targetPath}' does not exist.");
                Environment.Exit(1);
            }

            try
            {
                ProcessMP3Files(targetPath, stringToRemove, blankComment);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error: {ex.Message}");
                Environment.Exit(1);
            }
        }

        static void ProcessMP3Files(string directoryPath, string stringToRemove, bool blankComment)
        {
            // Find all MP3 files in the directory and subdirectories
            var mp3Files = Directory.GetFiles(directoryPath, "*.mp3", SearchOption.AllDirectories);

            if (mp3Files.Length == 0)
            {
                Console.WriteLine("No MP3 files found in the specified directory.");
                return;
            }

            Console.WriteLine($"Found {mp3Files.Length} MP3 file(s). Processing...");
            int processedCount = 0;
            int modifiedCount = 0;

            foreach (var filePath in mp3Files)
            {
                try
                {
                    Console.Write($"Processing: {Path.GetFileName(filePath)}... ");

                    bool fileModified = ProcessSingleMP3File(filePath, stringToRemove, blankComment);

                    if (fileModified)
                    {
                        modifiedCount++;
                        Console.WriteLine("Modified");
                    }
                    else
                    {
                        Console.WriteLine("No changes needed");
                    }

                    processedCount++;
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Error processing {filePath}: {ex.Message}");
                }
            }

            Console.WriteLine($"\nCompleted! Processed {processedCount} files, modified {modifiedCount} files.");
        }

        static bool ProcessSingleMP3File(string filePath, string stringToRemove, bool blankComment)
        {
            bool fileModified = false;

            using (var file = TagLib.File.Create(filePath))
            {
                var tag = file.Tag;
                bool tagModified = false;

                // Get all properties of the tag that we want to process
                var tagType = tag.GetType();
                var properties = tagType.GetProperties();

                foreach (var property in properties)
                {
                    // Skip properties that are not readable or writable
                    if (!property.CanRead || !property.CanWrite)
                        continue;

                    // Comment is cleared wholesale when --blank-comment is set
                    if (blankComment && property.Name == "Comment")
                        continue;

                    try
                    {
                        // Process string properties
                        if (property.PropertyType == typeof(string))
                        {
                            var value = (string?)property.GetValue(tag);
                            if (!string.IsNullOrEmpty(value) && value.Contains(stringToRemove))
                            {
                                var newValue = value.Replace(stringToRemove, "").Trim();
                                if (newValue != value)
                                {
                                    property.SetValue(tag, newValue);
                                    tagModified = true;
                                }
                            }
                        }
                        // Process string array properties
                        else if (property.PropertyType == typeof(string[]))
                        {
                            var value = (string[]?)property.GetValue(tag);
                            if (value != null && value.Length > 0)
                            {
                                var newValue = value
                                    .Select(s => s?.Replace(stringToRemove, "")?.Trim())
                                    .Where(s => !string.IsNullOrEmpty(s))
                                    .ToArray();

                                if (!value.SequenceEqual(newValue))
                                {
                                    property.SetValue(tag, newValue);
                                    tagModified = true;
                                }
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        // Skip properties that cause issues (some might be read-only or have special handling)
                        Console.WriteLine($"  Warning: Could not process property '{property.Name}': {ex.Message}");
                    }
                }

                // Process ID3v2 frames for additional metadata fields like "Encoded By"
                if (file.TagTypes.HasFlag(TagLib.TagTypes.Id3v2))
                {
                    var id3v2Tag = (TagLib.Id3v2.Tag)file.GetTag(TagLib.TagTypes.Id3v2);
                    if (id3v2Tag != null)
                    {
                        // Get all frames and process text-based ones
                        var frames = id3v2Tag.GetFrames().ToList();

                        foreach (var frame in frames)
                        {
                            try
                            {
                                // Process Text Information Frames (like TENC, TPUB, etc.)
                                if (frame is TagLib.Id3v2.TextInformationFrame textFrame)
                                {
                                    if (textFrame.Text != null && textFrame.Text.Length > 0)
                                    {
                                        var originalTexts = textFrame.Text.ToList();
                                        var modifiedTexts = new List<string>();
                                        bool frameModified = false;

                                        foreach (var text in originalTexts)
                                        {
                                            if (!string.IsNullOrEmpty(text) && text.Contains(stringToRemove))
                                            {
                                                var newText = text.Replace(stringToRemove, "").Trim();
                                                if (!string.IsNullOrEmpty(newText))
                                                {
                                                    modifiedTexts.Add(newText);
                                                    frameModified = true;
                                                }
                                                else
                                                {
                                                    frameModified = true; // Text was completely removed
                                                }
                                            }
                                            else if (!string.IsNullOrEmpty(text))
                                            {
                                                modifiedTexts.Add(text);
                                            }
                                        }

                                        if (frameModified)
                                        {
                                            if (modifiedTexts.Count > 0)
                                            {
                                                textFrame.Text = modifiedTexts.ToArray();
                                            }
                                            else
                                            {
                                                // Remove frame if all text was removed
                                                id3v2Tag.RemoveFrame(frame);
                                            }
                                            tagModified = true;
                                        }
                                    }
                                }
                                // Process URL Link Frames (like WOAR - Official artist webpage)
                                else if (frame is TagLib.Id3v2.UrlLinkFrame urlFrame)
                                {
                                    // Use reflection to get the URL property since the exact property name may vary
                                    var urlProperty = urlFrame.GetType().GetProperty("Text") ?? urlFrame.GetType().GetProperty("Url");
                                    if (urlProperty != null && urlProperty.CanRead && urlProperty.CanWrite)
                                    {
                                        var urlValue = urlProperty.GetValue(urlFrame) as string;
                                        if (!string.IsNullOrEmpty(urlValue) && urlValue.Contains(stringToRemove))
                                        {
                                            var newUrl = urlValue.Replace(stringToRemove, "").Trim();
                                            if (!string.IsNullOrEmpty(newUrl))
                                            {
                                                urlProperty.SetValue(urlFrame, newUrl);
                                                tagModified = true;
                                            }
                                            else
                                            {
                                                // Remove frame if URL was completely removed
                                                id3v2Tag.RemoveFrame(frame);
                                                tagModified = true;
                                            }
                                        }
                                        else
                                        {
                                            var urlValueArray = urlProperty.GetValue(urlFrame) as string[];
                                            if (urlValueArray != null && urlValueArray.Length > 0)
                                            {
                                                var modifiedArray = new List<string>();
                                                bool arrayModified = false;
                                                
                                                for (int i = 0; i < urlValueArray.Length; i++)
                                                {
                                                    if (!string.IsNullOrEmpty(urlValueArray[i]))
                                                    {
                                                        if (urlValueArray[i].Contains(stringToRemove))
                                                        {
                                                            var newValue = urlValueArray[i].Replace(stringToRemove, "").Trim();
                                                            if (!string.IsNullOrEmpty(newValue))
                                                            {
                                                                modifiedArray.Add(newValue);
                                                            }
                                                            arrayModified = true;
                                                        }
                                                        else
                                                        {
                                                            modifiedArray.Add(urlValueArray[i]);
                                                        }
                                                    }
                                                }
                                                
                                                if (arrayModified)
                                                {
                                                    if (modifiedArray.Count > 0)
                                                    {
                                                        // Reassign the entire array to notify the frame of changes
                                                        urlProperty.SetValue(urlFrame, modifiedArray.ToArray());
                                                        tagModified = true;
                                                    }
                                                    else
                                                    {
                                                        // Remove frame if all URLs were removed
                                                        id3v2Tag.RemoveFrame(frame);
                                                        tagModified = true;
                                                    }
                                                }
                                            }
                                        }
                                    }
                                }
                                // Process User Text Information Frames (TXXX)
                                else if (frame is TagLib.Id3v2.UserTextInformationFrame userTextFrame)
                                {
                                    if (userTextFrame.Text != null && userTextFrame.Text.Length > 0)
                                    {
                                        var originalTexts = userTextFrame.Text.ToList();
                                        var modifiedTexts = new List<string>();
                                        bool frameModified = false;

                                        foreach (var text in originalTexts)
                                        {
                                            if (!string.IsNullOrEmpty(text) && text.Contains(stringToRemove))
                                            {
                                                var newText = text.Replace(stringToRemove, "").Trim();
                                                if (!string.IsNullOrEmpty(newText))
                                                {
                                                    modifiedTexts.Add(newText);
                                                    frameModified = true;
                                                }
                                                else
                                                {
                                                    frameModified = true;
                                                }
                                            }
                                            else if (!string.IsNullOrEmpty(text))
                                            {
                                                modifiedTexts.Add(text);
                                            }
                                        }

                                        // Also check the description field
                                        if (!string.IsNullOrEmpty(userTextFrame.Description) && userTextFrame.Description.Contains(stringToRemove))
                                        {
                                            var newDescription = userTextFrame.Description.Replace(stringToRemove, "").Trim();
                                            userTextFrame.Description = newDescription;
                                            frameModified = true;
                                        }

                                        if (frameModified)
                                        {
                                            if (modifiedTexts.Count > 0 || !string.IsNullOrEmpty(userTextFrame.Description))
                                            {
                                                userTextFrame.Text = modifiedTexts.ToArray();
                                            }
                                            else
                                            {
                                                // Remove frame if all content was removed
                                                id3v2Tag.RemoveFrame(frame);
                                            }
                                            tagModified = true;
                                        }
                                    }
                                }
                            }
                            catch (Exception ex)
                            {
                                // Skip frames that cause issues
                                Console.WriteLine($"  Warning: Could not process frame '{frame.FrameId}': {ex.Message}");
                            }
                        }
                    }
                }

                if (blankComment)
                {
                    bool hadComment = !string.IsNullOrEmpty(tag.Comment);
                    TagLib.Id3v2.Tag? id3v2Tag = null;

                    if (file.TagTypes.HasFlag(TagLib.TagTypes.Id3v2))
                    {
                        id3v2Tag = (TagLib.Id3v2.Tag)file.GetTag(TagLib.TagTypes.Id3v2);
                        if (id3v2Tag != null && id3v2Tag.GetFrames<TagLib.Id3v2.CommentsFrame>().Any())
                            hadComment = true;
                    }

                    if (hadComment)
                    {
                        // Clears ID3v1 and the preferred ID3v2 comment. Described COMM
                        // frames are left behind by TagLib's setter, so remove them after.
                        tag.Comment = string.Empty;

                        if (id3v2Tag != null)
                        {
                            foreach (var frame in id3v2Tag.GetFrames<TagLib.Id3v2.CommentsFrame>().ToList())
                                id3v2Tag.RemoveFrame(frame);
                        }

                        tagModified = true;
                    }
                }

                // Save changes if any modifications were made
                if (tagModified)
                {
                    file.Save();
                    fileModified = true;
                }
            }

            return fileModified;
        }
    }
}