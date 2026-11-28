using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Drawing;
using System.Drawing.Printing;
using System.Windows.Forms;
using QL_Thi_Trac_Nghiem.BUS;
using QL_Thi_Trac_Nghiem.DAO;
using QL_Thi_Trac_Nghiem.DTO;

namespace QL_Thi_Trac_Nghiem.GUI
{
    public partial class FormSinhVien : Form
    {
        private readonly BaiThiBUS baiThiBUS = new BaiThiBUS();
        private readonly ExamConfigBUS examConfigBUS = new ExamConfigBUS();
        private readonly AdminDAO adminDAO = new AdminDAO();
        private string maSVHienTai = "SV01";
        private string hoTenSVHienTai = "";

        public FormSinhVien()
        {
            InitializeComponent();
            GanSuKien();
            this.Load += FormSinhVien_Load;
        }

        public FormSinhVien(string maSV, string hoTen = "") : this()
        {
            if (!string.IsNullOrWhiteSpace(maSV))
                this.maSVHienTai = maSV.Trim();
            this.hoTenSVHienTai = (hoTen ?? "").Trim();
        }

        private void GanSuKien()
        {
            cmbChonKyThi.SelectedIndexChanged += LocDanhSachDeThi_Changed;
            cmbNamHocSV.SelectedIndexChanged += LocDanhSachDeThi_Changed;
            cmbMonThiSV.SelectedIndexChanged += LocDanhSachDeThi_Changed;
            btnTaiLaiDeThi.Click += (s, e) => TaiDanhSachDeThi();
            btnBatDauLamBai.Click += BtnBatDauLamBai_Click;
            btnDangXuatSV.Click += (s, e) => this.Close();

            lsvLichSuBaiThi.SelectedIndexChanged += LsvLichSuBaiThi_SelectedIndexChanged;
            btnXuatPDFBangDiem.Click += BtnXuatPDFBangDiem_Click;
        }

        private void FormSinhVien_Load(object sender, EventArgs e)
        {
            DongBoKetNoi();
            examConfigBUS.DongBoTrangThaiDeThi();
            NapThongTinSinhVien();
            NapBoLocComboBox();
            TaiDanhSachDeThi();
            TaiLichSuBaiThi();
        }

        private static void DongBoKetNoi()
        {
            if (!string.IsNullOrWhiteSpace(DataProvider.ConnectionString)) return;
            try
            {
                using SqlConnection conn = MyConnection.GetConnection();
                if (!string.IsNullOrWhiteSpace(conn.ConnectionString))
                    DataProvider.ConnectionString = conn.ConnectionString;
            }
            catch
            {
                // Bỏ qua nếu chưa có kết nối
            }
        }

        private void NapThongTinSinhVien()
        {
            var dsSV = adminDAO.DocDSSV();
            var sv = dsSV.Find(x => string.Equals(x.MaSV, maSVHienTai, StringComparison.OrdinalIgnoreCase));
            if (sv != null)
            {
                txtThongTinSV.Text = sv.MaSV;
                txtHoTenSV.Text = $"{sv.HoLot} {sv.Ten}".Trim();
            }
            else
            {
                txtThongTinSV.Text = maSVHienTai;
                txtHoTenSV.Text = string.IsNullOrEmpty(hoTenSVHienTai) ? "Sinh viên dự thi" : hoTenSVHienTai;
            }
            txtNgayThi.Text = DateTime.Now.ToString("dd/MM/yyyy");
        }

        private void NapBoLocComboBox()
        {
            cmbChonKyThi.Items.Clear();
            cmbChonKyThi.Items.Add("Tất cả");
            foreach (var hk in adminDAO.GetDanhSachHocKy()) cmbChonKyThi.Items.Add(hk);
            cmbChonKyThi.SelectedIndex = 0;

            cmbNamHocSV.Items.Clear();
            cmbNamHocSV.Items.Add("Tất cả");
            foreach (var nh in adminDAO.GetDanhSachNamHoc()) cmbNamHocSV.Items.Add(nh);
            cmbNamHocSV.SelectedIndex = 0;

            cmbMonThiSV.Items.Clear();
            cmbMonThiSV.Items.Add("Tất cả");
            foreach (var m in adminDAO.GetAllMon()) cmbMonThiSV.Items.Add(m.TenMon);
            cmbMonThiSV.SelectedIndex = 0;
        }

        private void LocDanhSachDeThi_Changed(object sender, EventArgs e)
        {
            TaiDanhSachDeThi();
        }

        private List<ThongKeDeThiDTO> LayDanhSachDeThiHopLeChoSV(string kyThi, string namHoc, string monHoc)
        {
            DongBoKetNoi();
            examConfigBUS.DongBoTrangThaiDeThi();

            const string sql = @"
                SELECT dt.Ma_De,
                       ISNULL(m.Ten_Mon, dt.Ma_Mon) AS Ten_Mon,
                       ISNULL(kt.Ten_KT, dt.Ma_KT) AS Hoc_Ky,
                       ISNULL(kt.Nam_Hoc, '') AS Nam_Hoc,
                       dt.So_Cau_Hoi,
                       dt.Thoi_Gian,
                       CAST(COALESCE(dt.Ngay_Bat_Dau, kt.Ngay_Thi) AS DATE) AS Ngay_Bat_Dau,
                       CAST(COALESCE(dt.Ngay_Ket_Thuc, kt.Ngay_Ket_Thuc, kt.Ngay_Thi) AS DATE) AS Ngay_Ket_Thuc
                FROM De_Thi dt
                LEFT JOIN Mon m ON dt.Ma_Mon = m.Ma_Mon
                LEFT JOIN Ky_Thi kt ON dt.Ma_KT = kt.Ma_KT
                WHERE LTRIM(RTRIM(ISNULL(dt.Trang_Thai, ''))) = N'Đã đăng tải'
                  AND CAST(@Today AS DATE) >= CAST(COALESCE(dt.Ngay_Bat_Dau, kt.Ngay_Thi, @Today) AS DATE)
                  AND CAST(@Today AS DATE) <= CAST(COALESCE(dt.Ngay_Ket_Thuc, kt.Ngay_Ket_Thuc, kt.Ngay_Thi, @Today) AS DATE)
                ORDER BY dt.Ma_De DESC";

            DataTable dt = DataProvider.Instance.ExecuteQuery(
                sql,
                new[] { new SqlParameter("@Today", DateTime.Today) });

            var ketQua = new List<ThongKeDeThiDTO>();
            foreach (DataRow r in dt.Rows)
            {
                string maDe = r["Ma_De"]?.ToString()?.Trim() ?? "";
                string tenMon = r["Ten_Mon"]?.ToString()?.Trim() ?? "";
                string hocKy = r["Hoc_Ky"]?.ToString()?.Trim() ?? "";
                string nh = r["Nam_Hoc"]?.ToString()?.Trim() ?? "";
                int soCau = r["So_Cau_Hoi"] != DBNull.Value ? Convert.ToInt32(r["So_Cau_Hoi"]) : 0;
                int thoiGian = r["Thoi_Gian"] != DBNull.Value ? Convert.ToInt32(r["Thoi_Gian"]) : 0;

                if (!string.Equals(kyThi, "Tất cả", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(hocKy, kyThi, StringComparison.OrdinalIgnoreCase))
                    continue;

                if (!string.Equals(namHoc, "Tất cả", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(nh, namHoc, StringComparison.OrdinalIgnoreCase))
                    continue;

                if (!string.Equals(monHoc, "Tất cả", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(tenMon, monHoc, StringComparison.OrdinalIgnoreCase))
                    continue;

                ketQua.Add(new ThongKeDeThiDTO
                {
                    MaDe = maDe,
                    TenMon = tenMon,
                    HocKy = hocKy,
                    NamHoc = nh,
                    SoCauHoi = soCau,
                    ThoiGian = thoiGian
                });
            }

            return ketQua;
        }

        private void TaiDanhSachDeThi()
        {
            lsvDanhSachBaiThi.Items.Clear();
            txtNgayThi.Text = DateTime.Now.ToString("dd/MM/yyyy");
            string kyThi = cmbChonKyThi.SelectedItem?.ToString() ?? "Tất cả";
            string namHoc = cmbNamHocSV.SelectedItem?.ToString() ?? "Tất cả";
            string monHoc = cmbMonThiSV.SelectedItem?.ToString() ?? "Tất cả";

            var dsDe = LayDanhSachDeThiHopLeChoSV(kyThi, namHoc, monHoc);
            foreach (var de in dsDe)
            {
                ListViewItem item = new ListViewItem(de.MaDe);
                item.SubItems.Add(de.TenMon);
                item.SubItems.Add(de.HocKy);
                item.SubItems.Add(de.NamHoc);
                item.SubItems.Add(de.SoCauHoi.ToString());
                item.SubItems.Add(de.ThoiGian.ToString());
                item.Tag = de;
                lsvDanhSachBaiThi.Items.Add(item);
            }
        }

        private void BtnBatDauLamBai_Click(object sender, EventArgs e)
        {
            if (lsvDanhSachBaiThi.SelectedItems.Count == 0)
            {
                MessageBox.Show("Vui lòng chọn một đề thi trong danh sách để bắt đầu làm bài!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            ThongKeDeThiDTO deChon = (ThongKeDeThiDTO)lsvDanhSachBaiThi.SelectedItems[0].Tag;

            // Kiểm tra lại lần nữa ngay thời điểm bấm bắt đầu làm bài
            var dsHopLe = LayDanhSachDeThiHopLeChoSV("Tất cả", "Tất cả", "Tất cả");
            if (!dsHopLe.Exists(x => string.Equals(x.MaDe, deChon.MaDe, StringComparison.OrdinalIgnoreCase)))
            {
                MessageBox.Show("Đề thi chưa đến ngày mở hoặc đã hết hạn!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                TaiDanhSachDeThi();
                return;
            }

            using (FormLamBaiThi frmThi = new FormLamBaiThi(txtThongTinSV.Text.Trim(), deChon.MaDe, deChon.TenMon, deChon.ThoiGian))
            {
                this.Hide();
                var res = frmThi.ShowDialog();
                this.Show();

                if (res == DialogResult.OK && frmThi.KetQuaSauKhiNop != null)
                {
                    TaiDanhSachDeThi();
                    TaiLichSuBaiThi();
                    tabControl1.SelectedTab = tabPage2;

                    foreach (ListViewItem item in lsvLichSuBaiThi.Items)
                    {
                        if (item.Text == frmThi.KetQuaSauKhiNop.MaBT)
                        {
                            item.Selected = true;
                            item.EnsureVisible();
                            break;
                        }
                    }
                }
            }
        }

        // ================= PHẦN RESULT-FE: XEM KẾT QUẢ BÀI THI =================
        private void TaiLichSuBaiThi()
        {
            lsvLichSuBaiThi.Items.Clear();
            var dsLichSu = baiThiBUS.LayLichSuBaiThiSV(txtThongTinSV.Text.Trim());
            foreach (var bt in dsLichSu)
            {
                ListViewItem item = new ListViewItem(bt.MaBT);
                item.SubItems.Add(bt.MaDe);
                item.SubItems.Add(bt.TenMon);
                item.SubItems.Add(bt.ThoiGianBatDau.ToString("dd/MM/yyyy HH:mm:ss"));
                item.SubItems.Add(bt.ThoiGianKetThuc.ToString("dd/MM/yyyy HH:mm:ss"));
                item.SubItems.Add(bt.SoCauDung.ToString());
                item.SubItems.Add(bt.SoCauSai.ToString());
                item.SubItems.Add(bt.TongDiem.ToString("0.00"));
                item.Tag = bt;
                lsvLichSuBaiThi.Items.Add(item);
            }
        }

        private void LsvLichSuBaiThi_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (lsvLichSuBaiThi.SelectedItems.Count == 0) return;

            BaiThiDTO bt = (BaiThiDTO)lsvLichSuBaiThi.SelectedItems[0].Tag;
            txtTongDiem.Text = bt.TongDiem.ToString("0.00");
            txtSoCauDung.Text = bt.SoCauDung.ToString();
            txtSoCauSai.Text = bt.SoCauSai.ToString();
        }

        private void BtnXuatPDFBangDiem_Click(object sender, EventArgs e)
        {
            if (lsvLichSuBaiThi.Items.Count == 0)
            {
                MessageBox.Show("Chưa có dữ liệu lịch sử bài thi để in bảng điểm!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            PrintDocument pd = new PrintDocument();
            pd.DefaultPageSettings.Landscape = false;
            pd.PrintPage += (s, ev) =>
            {
                Font fTitle = new Font("Segoe UI", 16, FontStyle.Bold);
                Font fHeader = new Font("Segoe UI", 10, FontStyle.Bold);
                Font fBody = new Font("Segoe UI", 10, FontStyle.Regular);
                float y = 50;

                ev.Graphics.DrawString("BẢNG ĐIỂM KẾT QUẢ THI TRẮC NGHIỆM", fTitle, Brushes.DarkBlue, 160, y);
                y += 45;
                ev.Graphics.DrawString($"Mã sinh viên: {txtThongTinSV.Text}          Họ và tên: {txtHoTenSV.Text}", fHeader, Brushes.Black, 60, y);
                y += 25;
                ev.Graphics.DrawString($"Ngày xuất phiếu: {DateTime.Now:dd/MM/yyyy HH:mm}", fBody, Brushes.Black, 60, y);
                y += 35;

                ev.Graphics.DrawString("Mã BT", fHeader, Brushes.Black, 60, y);
                ev.Graphics.DrawString("Mã Đề", fHeader, Brushes.Black, 150, y);
                ev.Graphics.DrawString("Môn Học", fHeader, Brushes.Black, 230, y);
                ev.Graphics.DrawString("Đúng/Sai", fHeader, Brushes.Black, 430, y);
                ev.Graphics.DrawString("Tổng Điểm", fHeader, Brushes.Black, 530, y);
                ev.Graphics.DrawString("Ngày Thi", fHeader, Brushes.Black, 630, y);
                y += 25;
                ev.Graphics.DrawLine(Pens.Black, 60, y, 750, y);
                y += 10;

                foreach (ListViewItem item in lsvLichSuBaiThi.Items)
                {
                    BaiThiDTO bt = (BaiThiDTO)item.Tag;
                    ev.Graphics.DrawString(bt.MaBT, fBody, Brushes.Black, 60, y);
                    ev.Graphics.DrawString(bt.MaDe, fBody, Brushes.Black, 150, y);
                    ev.Graphics.DrawString(bt.TenMon, fBody, Brushes.Black, 230, y);
                    ev.Graphics.DrawString($"{bt.SoCauDung} / {bt.SoCauSai}", fBody, Brushes.Black, 430, y);
                    ev.Graphics.DrawString(bt.TongDiem.ToString("0.00"), fHeader, Brushes.Red, 540, y);
                    ev.Graphics.DrawString(bt.ThoiGianKetThuc.ToString("dd/MM/yyyy"), fBody, Brushes.Black, 630, y);
                    y += 28;
                }
            };

            PrintDialog dlg = new PrintDialog { Document = pd };
            if (dlg.ShowDialog() == DialogResult.OK)
            {
                pd.Print();
            }
        }

        private void tabPage2_Click(object sender, EventArgs e)
        {
            TaiLichSuBaiThi();
        }
    }
}