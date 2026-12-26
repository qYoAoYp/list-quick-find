using System;
using System.Collections.Generic;

namespace ListQuickFind.Core
{
    /// <summary>Indexes the loaded library once and resolves each keyword to matching files.</summary>
    public sealed class FileMatcher
    {
        private sealed class ContainsNode
        {
            public Dictionary<char, int> Next = new Dictionary<char, int>();
            public int Fail;
            public List<int> Outputs = new List<int>();
        }

        private static readonly List<FileEntry> Empty = new List<FileEntry>();
        private readonly MatchMode _mode;
        private readonly string[] _keywords;
        private Dictionary<string, List<FileEntry>> _exactBase;
        private Dictionary<string, List<FileEntry>> _exactFull;
        private List<FileEntry>[] _containsResults;

        public FileMatcher(List<FileEntry> files, string[] keywords, MatchMode mode)
        {
            _mode = mode;
            _keywords = keywords ?? new string[0];
            if (mode == MatchMode.ExactName)
            {
                _exactBase = new Dictionary<string, List<FileEntry>>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < files.Count; i++)
                {
                    Add(_exactBase, files[i].BaseName, files[i]);
                }
            }
            else if (mode == MatchMode.ExactNameAndExtension)
            {
                _exactFull = new Dictionary<string, List<FileEntry>>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < files.Count; i++) Add(_exactFull, files[i].Name, files[i]);
            }
            else
            {
                BuildContainsIndex(files);
            }
        }

        private static void Add(Dictionary<string, List<FileEntry>> map, string key, FileEntry file)
        {
            List<FileEntry> list;
            if (!map.TryGetValue(key, out list))
            {
                list = new List<FileEntry>();
                map.Add(key, list);
            }
            list.Add(file);
        }

        public List<FileEntry> Find(int keywordIndex)
        {
            string keyword = _keywords[keywordIndex];
            if (_mode == MatchMode.ContainsName)
            {
                List<FileEntry> list = _containsResults[keywordIndex];
                return list ?? Empty;
            }
            Dictionary<string, List<FileEntry>> map = _mode == MatchMode.ExactName ? _exactBase : _exactFull;
            List<FileEntry> found;
            if (map.TryGetValue(keyword, out found)) return found;
            return Empty;
        }

        private void BuildContainsIndex(List<FileEntry> files)
        {
            List<ContainsNode> nodes = new List<ContainsNode>();
            nodes.Add(new ContainsNode());

            for (int i = 0; i < _keywords.Length; i++)
            {
                string pattern = _keywords[i].ToLowerInvariant();
                int node = 0;
                for (int p = 0; p < pattern.Length; p++)
                {
                    char ch = pattern[p];
                    int next;
                    if (!nodes[node].Next.TryGetValue(ch, out next))
                    {
                        next = nodes.Count;
                        nodes.Add(new ContainsNode());
                        nodes[node].Next[ch] = next;
                    }
                    node = next;
                }
                nodes[node].Outputs.Add(i);
            }

            Queue<int> queue = new Queue<int>();
            foreach (KeyValuePair<char, int> edge in nodes[0].Next)
            {
                nodes[edge.Value].Fail = 0;
                queue.Enqueue(edge.Value);
            }
            while (queue.Count > 0)
            {
                int r = queue.Dequeue();
                foreach (KeyValuePair<char, int> edge in nodes[r].Next)
                {
                    char ch = edge.Key;
                    int u = edge.Value;
                    int f = nodes[r].Fail;
                    while (f != 0 && !nodes[f].Next.ContainsKey(ch)) f = nodes[f].Fail;
                    int failNext;
                    if (nodes[f].Next.TryGetValue(ch, out failNext) && failNext != u) nodes[u].Fail = failNext;
                    else nodes[u].Fail = 0;
                    nodes[u].Outputs.AddRange(nodes[nodes[u].Fail].Outputs);
                    queue.Enqueue(u);
                }
            }

            _containsResults = new List<FileEntry>[_keywords.Length];
            int[] lastSeen = new int[_keywords.Length];
            for (int i = 0; i < lastSeen.Length; i++) lastSeen[i] = -1;

            for (int fi = 0; fi < files.Count; fi++)
            {
                FileEntry file = files[fi];
                string text = file.LowerBaseName;
                int state = 0;
                for (int p = 0; p < text.Length; p++)
                {
                    char ch = text[p];
                    while (state != 0 && !nodes[state].Next.ContainsKey(ch)) state = nodes[state].Fail;
                    int nextState;
                    if (nodes[state].Next.TryGetValue(ch, out nextState)) state = nextState;
                    else state = 0;

                    List<int> outputs = nodes[state].Outputs;
                    for (int oi = 0; oi < outputs.Count; oi++)
                    {
                        int pi = outputs[oi];
                        if (lastSeen[pi] == fi) continue;
                        lastSeen[pi] = fi;
                        if (_containsResults[pi] == null) _containsResults[pi] = new List<FileEntry>();
                        _containsResults[pi].Add(file);
                    }
                }
            }
        }
    }
}
