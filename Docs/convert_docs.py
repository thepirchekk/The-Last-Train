from pathlib import Path
import re
from docx import Document
from docx.shared import Pt, Cm, RGBColor

root=Path(__file__).parent
for source, output in [('GDD-recovered.md','GDD.docx'),('RoadMap-recovered.md','RoadMap.docx')]:
    doc=Document()
    sec=doc.sections[0]
    sec.page_height=Cm(29.7); sec.page_width=Cm(21)
    sec.top_margin=sec.bottom_margin=Cm(2)
    sec.left_margin=sec.right_margin=Cm(2.2)
    for name in ['Normal','Title','Heading 1','Heading 2','Heading 3']:
        st=doc.styles[name]; st.font.name='Calibri'; st.font.color.rgb=RGBColor(0,0,0)
    doc.styles['Normal'].font.size=Pt(11)
    doc.styles['Normal'].paragraph_format.space_after=Pt(6)
    for line in (root/source).read_text(encoding='utf-8').splitlines():
        if not line.strip(): continue
        m=re.match(r'## \[Heading(\d)\] (.*)',line)
        if m:
            level=int(m[1]); doc.add_paragraph(m[2], 'Title' if level==1 else f'Heading {min(level-1,3)}')
        else:
            bullet=line.startswith('- ')
            p=doc.add_paragraph(style='List Bullet' if bullet else 'Normal')
            text=line[2:] if bullet else line
            for i,part in enumerate(re.split(r'\*\*(.*?)\*\*',text)):
                run=p.add_run(part); run.bold=bool(i%2)
    doc.save(root/output)
    check=Document(root/output)
    assert len(check.paragraphs)>50
    print(output,len(check.paragraphs),'paragraphs')
