"""Optional Chromium/Playwright layout probe. Reconstructed HTML, not live Blazor."""
from pathlib import Path
from html import escape
from playwright.sync_api import sync_playwright
import os
root=Path(__file__).resolve().parents[1]
css=(root/'TuyenSinh.Web/wwwroot/app.css').read_text()
labels=['Danh sách liên kết đơn','Circular Queue','Hash Table móc xích','Trie tìm tiền tố','Merge Sort','Binary Search','Max-Heap','Top K theo chỉ tiêu','AVL Tree','Graph và BFS']
owners=['Trần Hồng Duy','Nguyễn Ngọc Thành Thắng','Lò Khánh Toàn','Nguyễn Mai Thành','Vi Văn Quyến','Phạm Trúc Linh','Lê Nguyễn Diệu Lan','Hoàng Tiến Dũng','Lâm Gia Huy','Đỗ Hùng Phong']
def node(label,detail,children=()):
    return f'<div class="lab-tree-branch"><div class="lab-tree-node"><strong>{escape(label)}</strong><small>{escape(detail)}</small></div>'+('<div class="lab-tree-children">'+''.join(children)+'</div>' if children else '')+'</div>'
def make(scenario):
    idx={'merge':4,'avl':8,'trie':3}[scenario]
    topics=''.join(f'<button class="lab-topic {"current" if i==idx else ""}"><strong>{label}</strong><small>{owner}</small></button>' for i,(label,owner) in enumerate(zip(labels,owners)))
    if scenario=='merge':
        graphic='<div class="lab-cells">'+''.join(f'<div class="lab-cell {"highlighted" if i<4 else ""}"><strong>{x}</strong><small>[{i}] HS{i+1:02}</small></div>' for i,x in enumerate([28,21,14,21,17,25,30,12,28,20]))+'</div>'
        title='Trộn hai nửa đã sắp xếp';data='21, 14, 28, 21, 17, 25';explain='Đoạn xử lý [0,4) (cận phải không gồm). Chỉ các ô tô màu thuộc đoạn này.'
    elif scenario=='avl':
        graphic='<div class="lab-tree-scroll" tabindex="0">'+node('20','Gốc · h=3 · b=0',[node('10','Trái · h=2 · b=1',[node('5','Trái · h=1 · b=0')]),node('40','Phải · h=2 · b=0',[node('30','Trái · h=1 · b=0'),node('50','Phải · h=1 · b=0')])])+'</div>'
        title='Truy vấn khoảng 0–99';data='30, 10, 20, 40, 50, 5';explain='AVL cân bằng: Có; chiều cao 3; 6 khóa.'
    else:
        graphic='<div class="lab-tree-scroll" tabindex="0">'+node('Gốc','',[node('A','',[node('N','HS01',[node('H','HS02'),node('␣','',[node('N','',[node('A','HS03')])])])]),node('B','',[node('Ả','',[node('O','HS04')]),node('Ì','',[node('N','',[node('H','HS05')])])])])+'</div>'
        title='Thu kết quả';data='AN';explain='Có 3 hồ sơ khớp tiền tố AN.'
    source=['Algorithms.cs · ApplicantAlgorithms.MergeSort','Structures.cs · AuditAvl.Add / Find / Range','Structures.cs · NameTrie.Add / Prefix'][['merge','avl','trie'].index(scenario)]
    steps='8 / 8' if scenario=='avl' else '8 / 13'
    status='Kết thúc' if scenario=='avl' else 'Đang quan sát'
    return f'''<!doctype html><html lang="vi"><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><style>{css}</style><body><header class="top"><div class="identity"><span class="mark">TS</span><div><strong>QUẢN LÝ HỒ SƠ TUYỂN SINH</strong><small>Học viện Kỹ thuật và Công nghệ An ninh · Mô phỏng học tập</small></div></div><span class="tag">V3.0 · Cán bộ tuyển sinh</span></header><main><section class="panel learning-lab"><div class="lab-intro"><div><p class="eyebrow">PHÒNG HỌC · V3.0</p><h2>Trực quan hóa cấu trúc dữ liệu và giải thuật</h2><p>Quan sát từng thao tác bằng dữ liệu mẫu riêng. Không thay đổi hồ sơ, hàng đợi nghiệp vụ hoặc SQLite.</p></div><span class="lab-badge">10 chuyên đề</span></div><div class="lab-topics">{topics}</div><div class="lab-main"><aside class="lab-theory"><h3>{labels[idx]}</h3><span class="lab-owner">{owners[idx]}</span><h4>Bản chất</h4><p>Quan sát cấu trúc dữ liệu và từng thao tác, theo dõi cách thuật toán cập nhật trạng thái.</p><h4>Áp dụng trong tuyển sinh</h4><p>Tổ chức hồ sơ, tra cứu và thống kê trên dữ liệu giả lập.</p><h4>Độ phức tạp</h4><p>Đọc độ phức tạp theo thao tác và kích thước đầu vào.</p><h4>Mã nguồn cần đọc</h4><p class="lab-code">{source}</p></aside><div class="lab-workbench"><div class="lab-input"><h3>Dữ liệu đầu vào</h3><label>Dãy giá trị mẫu<input value="{data}"></label><div class="actions"><button>Chạy mô phỏng</button><button class="secondary">Dữ liệu mặc định</button></div></div><div class="lab-playback"><div class="lab-step-heading"><div><small>BƯỚC {steps}</small><h3>{title}</h3></div><span class="lab-badge">{status}</span></div><progress value="8" max="{8 if scenario=='avl' else 13}"></progress><p class="lab-explain">{explain}</p>{graphic}<div class="lab-controls actions"><button class="secondary">Đầu</button><button class="secondary">← Lùi</button><button>Tiếp →</button><button class="secondary">Cuối</button></div></div></div></div><p class="lab-footnote">Dữ liệu minh họa kiểm tra bố cục, không phải kết quả chạy Blazor.</p></section></main></body></html>'''
with sync_playwright() as p:
    browser=p.chromium.launch(executable_path=os.environ.get('CHROMIUM','/usr/bin/chromium'),args=['--no-sandbox'])
    for scenario in ['merge','avl','trie']:
        for w,h in [(1440,900),(1024,768),(768,1024),(390,844),(320,640)]:
            page=browser.new_page(viewport={'width':w,'height':h});page.set_content(make(scenario))
            sizes=page.evaluate('''() => ({width: document.documentElement.scrollWidth, viewport: innerWidth, tree: [...document.querySelectorAll('.lab-tree-scroll')].map(el=>[el.clientWidth,el.scrollWidth])})''')
            assert sizes['width']<=w+1,(scenario,w,sizes)
            print(f'{scenario} {w}x{h}: page width {sizes["width"]}, tree scroll {sizes["tree"]}; PASS')
            preview=os.environ.get('LAB_PREVIEW')
            if preview and scenario=='avl' and w==1440: page.screenshot(path=preview,full_page=True)
            page.close()
    browser.close()
print('15 layout probes passed (reconstructed static HTML with actual CSS, not Blazor runtime).')
