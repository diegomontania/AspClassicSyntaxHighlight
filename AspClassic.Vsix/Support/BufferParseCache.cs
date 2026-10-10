using System;
using System.Collections.Generic;
using AspClassic.Core.Model;
using Microsoft.VisualStudio.Text;

namespace AspClassic.Vsix.Support
{
    // Cache de parse por snapshot + buffer. Antes cada consumidor (structure,
    // outlining, par highlighting, classifier, hover, ctrl+click) guardava o
    // próprio campo de snapshot/parse: N parses idênticos do mesmo texto por
    // edit. A instância viaja na propriedade do buffer, então todos os
    // consumers do mesmo buffer compartilham um parse.
    //
    // O parse do Core é puro: o resultado só depende do texto, sem estado
    // mutável interno, logo é seguro guardá-lo e reusá-lo entre threads.
    internal sealed class BufferParseCache
    {
        private static readonly object Gate = new object();

        private readonly ITextBuffer _buffer;
        private readonly Func<string, ParseResult> _parse;
        private readonly object _lock = new object();

        private ITextSnapshot _snapshot;
        private string _text;
        private ParseResult _result;

        private BufferParseCache(ITextBuffer buffer, Func<string, ParseResult> parse)
        {
            _buffer = buffer;
            _parse = parse;
        }

        // Uma instância por buffer: GetOrCreateSingletonProperty garante que
        // dois consumidores que chegarem juntos recebam o mesmo cache.
        internal static BufferParseCache Get(ITextBuffer buffer, Func<string, ParseResult> parse)
        {
            if (buffer == null) return null;
            lock (Gate)
            {
                if (buffer.Properties.TryGetProperty(typeof(BufferParseCache), out BufferParseCache existing))
                    return existing;
                var created = new BufferParseCache(buffer, parse);
                buffer.Properties.AddProperty(typeof(BufferParseCache), created);
                return created;
            }
        }

        // Buffer dono do cache (o consumidor mapeia a view por ele).
        internal ITextBuffer Buffer => _buffer;

        // Texto e parse do snapshot atual, ambos do mesmo snapshot — um
        // consumidor nunca casa posições de um texto com regiões de outro.
        internal void Get(out ITextSnapshot snapshot, out string text, out ParseResult result)
        {
            var current = _buffer.CurrentSnapshot;
            lock (_lock)
            {
                if (!ReferenceEquals(_snapshot, current))
                {
                    text = current.GetText();
                    result = _parse(text);
                    _text = text;
                    _result = result;
                    _snapshot = current;
                }
                else
                {
                    text = _text;
                    result = _result;
                }
            }
            snapshot = current;
        }
    }
}
