using System.Text;
using Distrodeck.Application.Desktop;

namespace Distrodeck.Infrastructure.Settings;

internal sealed class TextFiles : ITextFiles
{
    // The mark at the start tells Excel that the letters are in UTF-8.
    public void Save(string path, string content) => File.WriteAllText(path, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
}
