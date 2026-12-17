#!/bin/bash
# Chờ phần thuật ngữ xong, tạo glossary, rồi dịch phần văn (Story trước).
cd "D:/VietHoa_HerosAdventure"; export PYTHONIOENCODING=utf-8; P=.venv/Scripts/python
until grep -q "^Xong:" data/agy_thuatngu.log 2>/dev/null; do sleep 60; done
$P tools/dich.py glossary
$P tools/agy_dich.py --pha van --nhom Story --so 100000 --song-song 4 > data/agy_van_story.log 2>&1
$P tools/agy_dich.py --pha van --so 100000 --song-song 4 > data/agy_van.log 2>&1
echo "HET"
