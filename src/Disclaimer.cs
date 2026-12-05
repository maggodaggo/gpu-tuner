// Haftungsausschluss: muss beim ersten Start akzeptiert werden, jederzeit wieder aufrufbar.
using System;
using System.Drawing;
using System.Windows.Forms;

namespace GpuTuner
{
    public static class Disclaimer
    {
        public const int Version = 1;

        public const string De =
"HAFTUNGSAUSSCHLUSS UND NUTZUNGSHINWEISE\r\n\r\n" +
"1. Kostenlose Software ohne Gewähr\r\n" +
"GPU Tuner wird unentgeltlich als Open-Source-Software unter der MIT-Lizenz bereitgestellt – „wie besehen“ (as is), ohne jede ausdrückliche oder stillschweigende Gewährleistung, insbesondere ohne Gewähr für Funktionsfähigkeit, Fehlerfreiheit, Eignung für einen bestimmten Zweck oder Kompatibilität mit bestimmter Hardware, bestimmten Treibern oder Spielen.\r\n\r\n" +
"2. Nutzung auf eigenes Risiko\r\n" +
"Das Programm verändert Einstellungen des NVIDIA-Grafiktreibers, der Grafikkarte (z. B. Power-Limit) und von Windows (Registrierung, Energiesparplan, geplante Aufgaben). Solche Änderungen können zu Instabilität, Abstürzen, Bildfehlern, höheren Temperaturen und höherer Stromaufnahme, Datenverlust, Fehlfunktionen von Spielen oder Anwendungen und im ungünstigsten Fall zu Hardwareschäden führen. Sie können außerdem Garantie- oder Gewährleistungsansprüche gegenüber Dritten (z. B. Hersteller oder Händler) beeinträchtigen. Die Nutzung erfolgt vollständig auf eigenes Risiko und in eigener Verantwortung.\r\n\r\n" +
"3. Haftungsbeschränkung\r\n" +
"Soweit gesetzlich zulässig, ist jede Haftung der Urheber und Mitwirkenden für Schäden jeder Art ausgeschlossen, insbesondere für Schäden an Hardware, Software und Daten, für entgangenen Gewinn, für Folgeschäden sowie für Kosten der Wiederherstellung. Für unentgeltlich überlassene Software haften die Urheber nach deutschem Recht grundsätzlich nur für Vorsatz und grobe Fahrlässigkeit (vgl. §§ 521, 524 BGB).\r\n\r\n" +
"4. Ausnahmen\r\n" +
"Unberührt bleiben die Haftung für Vorsatz und grobe Fahrlässigkeit, für Schäden aus der Verletzung des Lebens, des Körpers oder der Gesundheit, für arglistig verschwiegene Mängel sowie die Haftung nach dem Produkthaftungsgesetz, soweit diese gesetzlich zwingend ist.\r\n\r\n" +
"5. Eigene Vorsorge\r\n" +
"GPU Tuner sichert die NVIDIA-Profile vor der ersten Änderung. Diese Sicherungen ersetzen keine eigene Datensicherung. Für Datensicherung, die Überwachung von Temperaturen und die Einhaltung der Herstellervorgaben deiner Hardware bist du selbst verantwortlich. Änderungen am Mainboard-BIOS oder an der Firmware der Grafikkarte, auf die das Programm hinweist, nimmst du eigenverantwortlich vor.\r\n\r\n" +
"6. Keine Verbindung zu NVIDIA\r\n" +
"GPU Tuner ist ein unabhängiges Projekt. Es steht in keiner Verbindung zur NVIDIA Corporation, zu Microsoft oder zu Intel und wird von diesen weder unterstützt noch geprüft. NVIDIA, GeForce, RTX, DLSS und G-SYNC sind Marken oder eingetragene Marken der NVIDIA Corporation; alle anderen Marken gehören ihren jeweiligen Inhabern. Marken werden ausschließlich zur Beschreibung der Kompatibilität genannt.\r\n\r\n" +
"7. Software Dritter\r\n" +
"Optional genutzte Programme Dritter (z. B. Intel PresentMon) unterliegen ihren eigenen Lizenzen und Bedingungen.\r\n\r\n" +
"8. Salvatorische Klausel und Rechtswahl\r\n" +
"Sollte eine Bestimmung unwirksam sein, bleibt die Wirksamkeit der übrigen Bestimmungen unberührt; an die Stelle der unwirksamen Bestimmung tritt die gesetzlich zulässige Regelung, die ihrem Zweck am nächsten kommt. Es gilt das Recht der Bundesrepublik Deutschland, soweit nicht zwingende Verbraucherschutzvorschriften des Staates, in dem du deinen gewöhnlichen Aufenthalt hast, entgegenstehen.";

        public const string En =
"DISCLAIMER AND TERMS OF USE\r\n\r\n" +
"1. Free software without warranty\r\n" +
"GPU Tuner is provided free of charge as open-source software under the MIT License, \"as is\", without any express or implied warranty, in particular without any warranty of functionality, freedom from errors, fitness for a particular purpose, or compatibility with any specific hardware, drivers or games.\r\n\r\n" +
"2. Use at your own risk\r\n" +
"The program changes settings of the NVIDIA graphics driver, the graphics card (e.g. power limit) and Windows (registry, power plan, scheduled tasks). Such changes may cause instability, crashes, display artifacts, higher temperatures and power draw, data loss, malfunction of games or applications and, in the worst case, hardware damage. They may also affect warranty claims against third parties (e.g. the manufacturer or retailer). You use the program entirely at your own risk and responsibility.\r\n\r\n" +
"3. Limitation of liability\r\n" +
"To the extent permitted by law, the authors and contributors accept no liability for damages of any kind, in particular for damage to hardware, software or data, loss of profit, consequential damages or costs of recovery. Under German law, the authors of software provided free of charge are in principle liable only for intent and gross negligence (cf. sections 521 and 524 of the German Civil Code, BGB).\r\n\r\n" +
"4. Exceptions\r\n" +
"This does not affect liability for intent and gross negligence, for injury to life, body or health, for fraudulently concealed defects, or liability under the German Product Liability Act, insofar as such liability is mandatory by law.\r\n\r\n" +
"5. Your own precautions\r\n" +
"GPU Tuner backs up the NVIDIA profiles before the first change. These backups do not replace your own data backup. You are responsible for backing up your data, monitoring temperatures and complying with your hardware manufacturer's specifications. Any changes to the motherboard BIOS or graphics card firmware that the program refers to are made at your own responsibility.\r\n\r\n" +
"6. No affiliation with NVIDIA\r\n" +
"GPU Tuner is an independent project. It is not affiliated with, endorsed by or reviewed by NVIDIA Corporation, Microsoft or Intel. NVIDIA, GeForce, RTX, DLSS and G-SYNC are trademarks or registered trademarks of NVIDIA Corporation; all other trademarks belong to their respective owners. Trademarks are used solely to describe compatibility.\r\n\r\n" +
"7. Third-party software\r\n" +
"Optional third-party programs (e.g. Intel PresentMon) are subject to their own licenses and terms.\r\n\r\n" +
"8. Severability and governing law\r\n" +
"If any provision is invalid, the validity of the remaining provisions is not affected; the invalid provision shall be replaced by the legally permissible provision that comes closest to its purpose. The laws of the Federal Republic of Germany apply, unless mandatory consumer protection laws of your country of habitual residence provide otherwise.";

        /// <summary>Zeigt den Haftungsausschluss. requireAccept = erster Start (Ablehnen beendet das Programm).</summary>
        public static bool Show(IWin32Window owner, bool requireAccept)
        {
            using (var f = new Form())
            {
                f.Text = "GPU Tuner – " + (L.En ? "Disclaimer" : "Haftungsausschluss");
                f.BackColor = Theme.Bg; f.ForeColor = Theme.Text; f.Font = Theme.Base;
                f.AutoScaleDimensions = new SizeF(96F, 96F); f.AutoScaleMode = AutoScaleMode.Dpi;
                f.ClientSize = new Size(760, 620); f.MinimumSize = new Size(560, 420);
                f.StartPosition = owner == null ? FormStartPosition.CenterScreen : FormStartPosition.CenterParent;
                f.MinimizeBox = false; f.MaximizeBox = false; f.ShowInTaskbar = owner == null;
                try { f.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

                bool en = L.En;
                var head = new Panel { Dock = DockStyle.Top, Height = 46, BackColor = Theme.Side };
                var title = new Label { Text = en ? "Please read before use" : "Bitte vor der Nutzung lesen", Font = Theme.H2, ForeColor = Theme.Accent, AutoSize = true, Location = new Point(14, 12) };
                var lang = Theme.Combo(120);
                lang.Items.AddRange(new object[] { "Deutsch", "English" });
                lang.SelectedIndex = en ? 1 : 0;
                lang.Anchor = AnchorStyles.Top | AnchorStyles.Right;
                head.Controls.Add(title); head.Controls.Add(lang);
                head.Resize += (s, e) => lang.Location = new Point(head.Width - lang.Width - 14, 11);

                var box = new TextBox
                {
                    Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill,
                    BackColor = Theme.Card, ForeColor = Theme.Text, BorderStyle = BorderStyle.None, Font = Theme.Base,
                    Text = en ? En : De, TabStop = false
                };
                var boxWrap = new Panel { Dock = DockStyle.Fill, Padding = new Padding(14, 12, 14, 12), BackColor = Theme.Bg };
                boxWrap.Controls.Add(box);

                var foot = new Panel { Dock = DockStyle.Bottom, Height = requireAccept ? 92 : 56, BackColor = Theme.Side };
                var chk = Theme.Check(en ? "I have read the disclaimer and accept it." : "Ich habe den Haftungsausschluss gelesen und akzeptiere ihn.");
                chk.Location = new Point(14, 12);
                chk.BackColor = Theme.Side;
                var ok = Theme.Btn(requireAccept ? (en ? "Accept" : "Akzeptieren") : "OK", true, 140);
                var no = Theme.Btn(en ? "Decline and exit" : "Ablehnen und beenden", false, 190);
                ok.Anchor = no.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
                foot.Controls.Add(ok);
                if (requireAccept) { foot.Controls.Add(chk); foot.Controls.Add(no); ok.Enabled = false; }
                foot.Resize += (s, e) =>
                {
                    ok.Location = new Point(foot.Width - ok.Width - 14, foot.Height - ok.Height - 12);
                    no.Location = new Point(ok.Left - no.Width - 10, ok.Top);
                };
                chk.CheckedChanged += (s, e) => ok.Enabled = chk.Checked;
                lang.SelectedIndexChanged += (s, e) =>
                {
                    bool e2 = lang.SelectedIndex == 1;
                    box.Text = e2 ? En : De;
                    title.Text = e2 ? "Please read before use" : "Bitte vor der Nutzung lesen";
                    chk.Text = e2 ? "I have read the disclaimer and accept it." : "Ich habe den Haftungsausschluss gelesen und akzeptiere ihn.";
                    if (requireAccept) { ok.Text = e2 ? "Accept" : "Akzeptieren"; no.Text = e2 ? "Decline and exit" : "Ablehnen und beenden"; }
                    f.Text = "GPU Tuner – " + (e2 ? "Disclaimer" : "Haftungsausschluss");
                    if (requireAccept) App.ChosenLang = e2 ? "en" : "de"; // Sprache gleich für das Programm übernehmen
                };
                ok.Click += (s, e) => { f.DialogResult = DialogResult.OK; f.Close(); };
                no.Click += (s, e) => { f.DialogResult = DialogResult.Cancel; f.Close(); };

                f.Controls.Add(boxWrap); f.Controls.Add(foot); f.Controls.Add(head);
                f.AcceptButton = requireAccept ? null : ok;
                var res = owner == null ? f.ShowDialog() : f.ShowDialog(owner);
                return res == DialogResult.OK;
            }
        }
    }
}
