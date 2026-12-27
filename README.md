# OZGL4_2

## 메인 씬을 열기 전에

Unity `6000.3.30f1` 기준입니다. `Assets/ThirdParty` 아래의 외부 에셋은 Git에 들어 있지 않습니다. 팀에서 사용하는 패키지를 원래 `.meta`와 함께 설치하세요. 임포트된 폴더를 옮길 때는 Unity의 Project 창을 사용합니다.

| 대상 | 패키지와 확인 기준 | 설치할 폴더 |
| --- | --- | --- |
| 메인 씬 하늘 재질 | Dark Fantasy Bandit Camp & Wilderness 1.0 | `Assets/ThirdParty/Maps/BanditCamp` |
| 플레이어 무기와 제어 스크립트 | SwordShieldGirl 팀 보관본 | `Assets/ThirdParty/Characters/SwordShieldGirl` |
| 플레이어 의상과 충돌 처리 | Magica Cloth 2.18.1 | `Assets/ThirdParty/MagicaCloth2` |

SwordShieldGirl은 배포 버전 표기가 없어 파일로 구분합니다. 팀 보관본의 SHA-256 앞 12자리는 검 모델 `994A543AF247`, 무기 스크립트 `27B268C686CB`, 무기 재질 `022FBFEB98CB`입니다. BanditCamp의 하늘 재질은 원본 패키지와 내용이 달라서 팀에서 설정한 재질을 사용합니다.

### 설치 확인

저장소 루트에서 PowerShell로 실행하세요. `BuildScene.unity`와 `Player.prefab`이 직접 참조하는 외부 파일 6개를 확인합니다.

```powershell
$assets = [ordered]@{
    'Maps/BanditCamp/Materials/DF_Sky.mat' = 'b3e74ad3460745941a61724bd61d12d8'
    'Characters/SwordShieldGirl/Materials/Weapon/Weapon_Shield_Axe_01.mat' = 'f4070ed1473e9ff4f9487e4c56117727'
    'Characters/SwordShieldGirl/Models/Weapon/Weapon_SS_Sword.fbx' = '1e32b1a6eab77a3488625d61b1680998'
    'Characters/SwordShieldGirl/Scripts/Character_Weapon_Controller.cs' = 'dabaf2f856c5ede49beb8a6f964f4422'
    'MagicaCloth2/Scripts/Core/Cloth/Collider/MagicaSphereCollider.cs' = 'f2b68b2c7953ebb479b78627f19a6ccb'
    'MagicaCloth2/Scripts/Core/Cloth/MagicaCloth.cs' = 'bdbd3ce05f5b45942b56ede5c9b38364'
}
foreach ($key in $assets.Keys) {
    $path = Join-Path 'Assets/ThirdParty' $key
    $state = if (!(Test-Path -LiteralPath $path -PathType Leaf)) { '파일 누락' }
    elseif (!(Test-Path -LiteralPath "$path.meta" -PathType Leaf)) { '메타 누락' }
    elseif ((Get-Content -LiteralPath "$path.meta") -notcontains "guid: $($assets[$key])") { 'GUID 불일치' }
    else { '정상' }
    "$state  $key"
}
```

누락된 파일은 해당 패키지에서 다시 가져오세요. GUID가 다르면 팀 보관본의 파일과 `.meta`가 한 쌍인지 확인하세요. 씬이나 프리팹의 GUID를 직접 고치면 다른 팀원의 연결이 끊길 수 있습니다.
