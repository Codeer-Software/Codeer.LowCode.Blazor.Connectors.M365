using Codeer.LowCode.Blazor.DesignLogic;
using System.Collections.Concurrent;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Codeer.LowCode.Blazor.Connectors.M365.Server
{
    /// <summary>
    /// 表の定義 (メタ情報) を保存したファイル (sharepoint.&lt;データソース名&gt;.metadata.json)。デザインのプロジェクトのサーバー専用ファイルに置き、
    /// デザインと一緒に配られる (App.zip に入る)。デザイナも Web アプリもこのファイルから表の定義を読む (SharePoint に取りに行かない)。
    /// 接続の情報 (テナント・アプリの登録・シークレット・サイト) は入らない。列の表示名・選択肢・参照の相手も入れる (画面を作るときの手がかり)。
    /// リストの ID は実行時の接続文字列の Lists のものを使う (ファイルのリストの ID は書き出したときの環境のもの)。
    /// </summary>
    public sealed class SharePointMetadataFile
    {
        class TableData
        {
            public string Name { get; set; } = string.Empty;
            public string ListId { get; set; } = string.Empty;
            public List<ColumnData> Columns { get; set; } = new();
        }

        class ColumnData
        {
            public string Name { get; set; } = string.Empty;
            public SharePointColumnKind Kind { get; set; }
            public bool ReadOnly { get; set; }
            [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
            public bool Required { get; set; }
            /// <summary>インデックス付きの列 (SharePoint に条件を渡して絞れる)。</summary>
            [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
            public bool Indexed { get; set; }
            [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            public string? DisplayName { get; set; }
            [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            public List<string>? Choices { get; set; }
            /// <summary>参照の相手のリストの ID。</summary>
            [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            public string? LookupListId { get; set; }
            /// <summary>参照の相手の表名 (接続の Lists にあれば)。</summary>
            [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            public string? LookupTable { get; set; }
        }

        class FileData
        {
            public List<TableData> Tables { get; set; } = new();
        }

        static readonly JsonSerializerOptions _jsonOptions = new()
        {
            WriteIndented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            Converters = { new JsonStringEnumConverter() },
        };

        static readonly ConcurrentDictionary<string, SemaphoreSlim> _updateLocks = new(StringComparer.OrdinalIgnoreCase);

        //読んだ定義 (場所とデータソースごと)。中身 (プロジェクト) か App.zip の更新日時と大きさ (配られたデザイン) が変わるまで使い回す。
        //値は差し替えるだけで中を変えないので、読む側はロックなしで使える。同じ場所を同時に読み直すのは 1 つだけ (Entry のロック)
        sealed class Entry
        {
            public object Sync { get; } = new();
            public (object Stamp, List<SharePointTableDefinition> Tables)? Loaded { get; set; }
        }

        static readonly ConcurrentDictionary<string, Entry> _cache = new(StringComparer.OrdinalIgnoreCase);

        readonly string _directory;
        readonly bool _isDeployedDesign;

        SharePointMetadataFile(string directory, bool isDeployedDesign)
        {
            //空は今のフォルダ (本体が App.zip を探す場所と同じ)
            _directory = string.IsNullOrEmpty(directory) ? Directory.GetCurrentDirectory() : Path.GetFullPath(directory);
            _isDeployedDesign = isDeployedDesign;
        }

        /// <summary>デザインのプロジェクトのファイル (デザイナ用)。</summary>
        /// <param name="projectDirectory">デザインのプロジェクトのフォルダ。</param>
        public static SharePointMetadataFile FromProject(string projectDirectory) => new(projectDirectory, false);

        /// <summary>配られたデザイン (App.zip) の中のファイル (Web アプリ用)。App.zip が差し替わると次の読み出しから新しい内容になる。</summary>
        /// <param name="designFileDirectory">App.zip のあるフォルダ。</param>
        public static SharePointMetadataFile FromDeployedDesign(string designFileDirectory) => new(designFileDirectory, true);

        internal static string GetFileName(string dataSourceName)
            => $"sharepoint.{string.Concat(dataSourceName.Select(c => char.IsLetterOrDigit(c) || c is '_' or '-' or '.' ? c : '_'))}.metadata.json";

        /// <summary>
        /// 接続の Lists の全部のリストの列の定義を読み直して、プロジェクトのサーバー専用ファイルに保存する (次のデプロイでデザインと一緒に配られる)。
        /// 読めなければファイルを変えない。書き終えてから置き換える (途中で失敗しても前のファイルが残る)。同じファイルの更新は直列にする。
        /// </summary>
        /// <param name="connection">SharePoint への接続。</param>
        /// <param name="projectDirectory">デザインのプロジェクトのフォルダ。</param>
        public static async Task UpdateAsync(SharePointConnection connection, string projectDirectory)
        {
            var fileName = GetFileName(connection.Settings.Name);
            var updateLock = _updateLocks.GetOrAdd(Path.Combine(Path.GetFullPath(projectDirectory), fileName), _ => new SemaphoreSlim(1, 1));
            await updateLock.WaitAsync();
            try
            {
                var tables = await connection.ReloadTableDefinitionsAsync();
                var bytes = Serialize(tables);
                //書く内容を読み直して、同じ定義になることを確かめてから書く
                var written = Parse(bytes, fileName);
                if (written.Count != tables.Count || written.Sum(e => e.Columns.Count) != tables.Sum(e => e.Columns.Count))
                    throw new M365Exception($"The SharePoint metadata file '{fileName}' could not be written correctly.");
                DesignDataFileManager.WriteProjectServerFile(projectDirectory, fileName, bytes);
            }
            finally
            {
                updateLock.Release();
            }
        }

        static byte[] Serialize(List<SharePointTableDefinition> tables)
        {
            var data = new FileData
            {
                Tables = tables.OrderBy(e => e.Name, StringComparer.Ordinal).Select(table => new TableData
                {
                    Name = table.Name,
                    ListId = table.ListId,
                    Columns = table.Columns.Select(e => new ColumnData
                    {
                        Name = e.Name,
                        Kind = e.Kind,
                        ReadOnly = e.IsReadOnly,
                        Required = e.IsRequired,
                        Indexed = e.IsIndexed,
                        DisplayName = e.DisplayName,
                        Choices = e.Choices,
                        LookupListId = e.LookupListId,
                        LookupTable = e.LookupTable,
                    }).ToList(),
                }).ToList(),
            };
            return Encoding.UTF8.GetBytes(JsonSerializer.Serialize(data, _jsonOptions));
        }

        /// <summary>このファイルの表の定義 (リストの ID は書き出したときのもの)。ファイルが無ければ空。</summary>
        internal List<SharePointTableDefinition> Load(string dataSourceName)
        {
            var fileName = GetFileName(dataSourceName);
            var entry = _cache.GetOrAdd((_isDeployedDesign ? "zip|" : "project|") + _directory + "|" + fileName, _ => new Entry());
            lock (entry.Sync)
            {
                if (_isDeployedDesign)
                {
                    //App.zip の更新日時と大きさで差し替えを知る (読む前に取る。読む間に差し替わっても、次の読み出しで日時が違うので読み直す)
                    var stamp = ZipStamp();
                    if (entry.Loaded is { } loaded && loaded.Stamp.Equals(stamp)) return loaded.Tables;
                    using var stream = DesignDataFileManager.GetServerFile(_directory, fileName);
                    var tables = stream == null ? new List<SharePointTableDefinition>() : Parse(stream.ToArray(), fileName);
                    entry.Loaded = (stamp, tables);
                    return tables;
                }
                else
                {
                    //プロジェクトのファイルは中身で比べる (小さいファイルなので読むのは毎回。解釈は変わったときだけ)
                    var bytes = DesignDataFileManager.ReadProjectServerFile(_directory, fileName);
                    var content = bytes == null ? string.Empty : Convert.ToBase64String(bytes);
                    if (entry.Loaded is { } loaded && loaded.Stamp.Equals(content)) return loaded.Tables;
                    var tables = bytes == null ? new List<SharePointTableDefinition>() : Parse(bytes, fileName);
                    entry.Loaded = (content, tables);
                    return tables;
                }
            }
        }

        //App.zip の名前は本体の配置の決まり (DesignDataFileManager が読む <フォルダ>/App.zip)
        (bool Exists, DateTime LastWriteTimeUtc, long Length) ZipStamp()
        {
            var zip = new FileInfo(Path.Combine(_directory, "App.zip"));
            return zip.Exists ? (true, zip.LastWriteTimeUtc, zip.Length) : (false, default, 0);
        }

        /// <summary>表がファイルに無いときのエラー (どこを直せばよいかを入れる)。</summary>
        internal M365Exception TableNotFound(string dataSourceName, string table)
            => new(_isDeployedDesign
                ? $"Table '{table}' is not in the SharePoint metadata ({GetFileName(dataSourceName)}) of the deployed design. Update the SharePoint metadata in the designer and deploy the design again."
                : $"Table '{table}' is not in the SharePoint metadata ({GetFileName(dataSourceName)}) of the design project. Update the SharePoint metadata (Tools menu of the designer).",
                M365ErrorKind.NotFound);

        static List<SharePointTableDefinition> Parse(byte[] bytes, string fileName)
        {
            FileData? data;
            try
            {
                data = JsonSerializer.Deserialize<FileData>(bytes, _jsonOptions);
            }
            catch (JsonException e)
            {
                throw new M365Exception($"The SharePoint metadata file '{fileName}' cannot be read. Update the SharePoint metadata again.", M365ErrorKind.NotSupported, e);
            }
            var tables = new List<SharePointTableDefinition>();
            foreach (var table in data?.Tables ?? new())
            {
                //手で直したファイルの null (要素・Columns) は無いものとして読む
                if (string.IsNullOrEmpty(table?.Name)) continue;
                var definition = new SharePointTableDefinition { Name = table.Name, ListId = table.ListId ?? string.Empty };
                foreach (var column in (table.Columns ?? new()).Where(e => !string.IsNullOrEmpty(e?.Name)))
                {
                    definition.Columns.Add(new SharePointColumnDefinition
                    {
                        Name = column.Name,
                        Kind = column.Kind,
                        IsReadOnly = column.ReadOnly,
                        IsRequired = column.Required,
                        IsIndexed = column.Indexed,
                        DisplayName = column.DisplayName,
                        Choices = column.Choices,
                        LookupListId = column.LookupListId,
                        LookupTable = column.LookupTable,
                    });
                }
                //行の ID・版の列が無い定義 (手で直して壊れたファイル) は使えない
                if (definition.FindColumn(SharePointTableDefinition.KeyColumn) == null || definition.FindColumn(SharePointTableDefinition.ETagColumn) == null) continue;
                tables.Add(definition);
            }
            return tables;
        }
    }
}
