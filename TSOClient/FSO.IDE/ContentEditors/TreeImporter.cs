using FSO.Common;
using FSO.Files.Formats.IFF;
using FSO.Files.FSO;

namespace FSO.IDE.ContentEditors
{
    public partial class TreeImporter : Form
    {
        public TreeImporter()
        {
            InitializeComponent();
        }

        private void FolderBrowse(FolderBrowserDialog dialog)
        {
            // ༼ つ ◕_◕ ༽つ IMPEACH STAThread ༼ つ ◕_◕ ༽つ
            var wait = new AutoResetEvent(false);
            var thread = new Thread(() => {
                dialog.ShowDialog();
                wait.Set();
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            wait.WaitOne();
            return;
        }

        private void SelectFolderButton_Click(object sender, EventArgs e)
        {
            var dialog = new FolderBrowserDialog
            {
                Description = "Select the game directory for an old version and click import to add to the database."
            };

            FolderBrowse(dialog);

            if (dialog.SelectedPath == "") return;
            PathBox.Text = dialog.SelectedPath;
        }

        private int ImportTreeFolder(FSOTreeDatabase db, string folder)
        {
            var items = Directory.GetFileSystemEntries(folder);
            int sum = 0;

            foreach (var item in items)
            {
                if (Directory.Exists(item))
                {
                    sum += ImportTreeFolder(db, item);
                }
                else if (Path.GetExtension(item).Equals(".iff", StringComparison.InvariantCultureIgnoreCase))
                {
                    try
                    {
                        var iff = new IffFile(item);
                        sum += db.AddFromIff(iff);
                    }
                    catch
                    {
                        // Skip...
                    }
                }
            }

            return sum;
        }

        private void ImportButton_Click(object sender, EventArgs e)
        {
            var selectedPath = PathBox.Text;
            StatusLabel.Text = "Importing TREEs...";

            if (!Directory.Exists(selectedPath))
            {
                MessageBox.Show("Couldn't find the specified directory.", "TREE import failed");
                StatusLabel.Text = "Invalid directory.";
                return;
            }

            var db = Content.Content.Get().WorldObjects.TreeDatabase;

            int total = ImportTreeFolder(db, selectedPath);

            if (total == 0)
            {
                MessageBox.Show("Found 0 TREEs.\nYou should use this tool on a \"Pre-Alpha\" or \"Edith\" build of the game.", "TREE import failed");
                StatusLabel.Text = "No TREEs found.";
            }
            else
            {
                try
                {
                    string treePath = Path.Combine(FSOEnvironment.UserDir, "fallback_trees.ftre");
                    using var file = File.OpenWrite(treePath);

                    db.Write(file);

                    MessageBox.Show($"Imported {total} TREEs.", "TREE import success");
                    StatusLabel.Text = $"Imported {total} TREEs.";
                }
                catch
                {
                    MessageBox.Show("Couldn't save the tree database.", "TREE import failed");
                    StatusLabel.Text = $"Failed to save...";
                }
            }
        }

        private void TreeImporter_Load(object sender, EventArgs e)
        {

        }
    }
}
