with open(r'C:\Unity\Block\Assets\Scripts\Simulation\SimulationRunner.cs', 'r', encoding='utf-8', errors='ignore') as f:
    text = f.read()

good_block = '''                        // 주방장 대답
                        string chefResponse;
                        if (isFirstFood)
                            chefResponse = "주방장: 네, 알겠습니다!\\n<size=30>(좌클릭 또는 스페이스 바를 누르세요!)</size>";
                        else
                            chefResponse = "주방장: 알겠습니다!\\n<size=30>(좌클릭 또는 스페이스 바를 누르세요!)</size>";'''

start_marker = 'HideGuestSubtitle();'
end_marker = 'ShowSubtitle(chefResponse);'

start_idx = text.find(start_marker)
end_idx = text.find(end_marker)

if start_idx != -1 and end_idx != -1:
    new_text = text[:start_idx + len(start_marker)] + '\n\n' + good_block + '\n                        \n                        ' + text[end_idx:]
    with open(r'C:\Unity\Block\Assets\Scripts\Simulation\SimulationRunner.cs', 'w', encoding='utf-8') as f:
        f.write(new_text)
    print('Fixed chefResponse block!')
else:
    print('Could not find markers!')
