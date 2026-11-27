namespace FSO.IDE.ContentEditors
{
    partial class TreeImporter
    {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(TreeImporter));
            label1 = new Label();
            PathBox = new TextBox();
            ImportButton = new Button();
            SelectFolderButton = new Button();
            StatusLabel = new Label();
            SuspendLayout();
            // 
            // label1
            // 
            label1.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            label1.Location = new Point(12, 9);
            label1.Name = "label1";
            label1.Size = new Size(430, 136);
            label1.TabIndex = 0;
            label1.Text = resources.GetString("label1.Text");
            // 
            // PathBox
            // 
            PathBox.Location = new Point(12, 139);
            PathBox.Name = "PathBox";
            PathBox.Size = new Size(349, 22);
            PathBox.TabIndex = 1;
            // 
            // ImportButton
            // 
            ImportButton.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            ImportButton.Location = new Point(367, 177);
            ImportButton.Name = "ImportButton";
            ImportButton.Size = new Size(75, 23);
            ImportButton.TabIndex = 2;
            ImportButton.Text = "Import";
            ImportButton.UseVisualStyleBackColor = true;
            ImportButton.Click += ImportButton_Click;
            // 
            // SelectFolderButton
            // 
            SelectFolderButton.Location = new Point(367, 139);
            SelectFolderButton.Name = "SelectFolderButton";
            SelectFolderButton.Size = new Size(75, 23);
            SelectFolderButton.TabIndex = 3;
            SelectFolderButton.Text = "Select...";
            SelectFolderButton.UseVisualStyleBackColor = true;
            SelectFolderButton.Click += SelectFolderButton_Click;
            // 
            // StatusLabel
            // 
            StatusLabel.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            StatusLabel.AutoSize = true;
            StatusLabel.Location = new Point(12, 182);
            StatusLabel.Name = "StatusLabel";
            StatusLabel.Size = new Size(144, 13);
            StatusLabel.TabIndex = 4;
            StatusLabel.Text = "Current database is empty.";
            // 
            // TreeImporter
            // 
            AutoScaleDimensions = new SizeF(6F, 13F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(454, 212);
            Controls.Add(StatusLabel);
            Controls.Add(SelectFolderButton);
            Controls.Add(ImportButton);
            Controls.Add(PathBox);
            Controls.Add(label1);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            Icon = (Icon)resources.GetObject("$this.Icon");
            MaximizeBox = false;
            Name = "TreeImporter";
            Text = "Import TREEs";
            Load += TreeImporter_Load;
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private Label label1;
        private TextBox PathBox;
        private Button ImportButton;
        private Button SelectFolderButton;
        private Label StatusLabel;
    }
}