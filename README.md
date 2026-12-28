# Civic Pressure

A Cities: Skylines 1 mod that turns city problems into citizen complaints, administrative challenges, protests and riots.

## Current status / 현재 상태

**Latest version: 0.6.9-4, riot and complaint fixes.** Riots now start in the district you pick and end once nobody at the scene is resisting. Rioters build barricades when police call for armed support, and marches cross bridges that have sidewalks. Fire coverage, school and recurring complaints are counted correctly. Job complaints show job seekers and openings by education. The [0.6.9-4 files](release/0.6.9-4/) are here, with the full [change notes](release/0.6.9-4/change-notes-en.txt). Steam Workshop updates are published separately.

City Council is under development in a separate local version and has not been released. The source in this repository is for 0.6.9-4.

**최신 버전: 0.6.9-4, 폭동·민원 오류 수정.** 폭동이 고른 구에서 바로 시작되고, 현장에 저항하는 사람이 없으면 끝납니다. 경찰이 무장 지원을 요청하면 폭동대가 바리케이드를 쌓고, 행렬은 인도가 있는 다리를 건넙니다. 소방 범위와 학교 미배정, 재발 민원의 집계를 바로잡았습니다. 일자리 민원에는 학력별 구직자와 빈자리가 나옵니다. [0.6.9-4 배포 파일](release/0.6.9-4/)과 [변경 내역](release/0.6.9-4/change-notes-ko.txt)을 여기서 볼 수 있습니다. Steam 창작마당 업데이트는 따로 게시합니다.

시의회는 별도의 로컬 개발본에서 개발 중이며 아직 출시되지 않았습니다. 이 저장소의 소스는 0.6.9-4 버전입니다.

## Features

- Citizen complaints based on city conditions, with City Hall and district offices.
- Citizen visits, facility opposition, administrative reviews and district trust.
- Protests, riots, vehicle attacks and police responses.
- Support for Korean, English, Simplified Chinese, Japanese and Spanish, plus a community French translation.

## Installation

Subscribe to [Civic Pressure on Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3802426237) and its required dependency, [Harmony 2](https://steamcommunity.com/sharedfiles/filedetails/?id=2040656402). Enable both mods, load a city and press **Ctrl + /** to open the administration panel. The shortcut can be changed in mod options.

Unified UI and Real Time are optional.

## Building

The source targets .NET Framework 3.5. On Windows, use `build.ps1` with a local Cities: Skylines 1 installation and CitiesHarmony.Harmony.dll. Run `build.ps1 -Dev` for the separate developer build. Game assemblies and Harmony are not included in this repository.

## 한국어 소개

Civic Pressure는 도시 문제를 시민 민원과 행정 과제, 시위와 폭동으로 이어주는 Cities: Skylines 1 모드입니다. 시청과 구청을 지정해 민원을 처리하고, 시민 방문과 시설 반대, 행정 평가 및 경찰 대응을 살펴볼 수 있습니다.

[스팀 창작마당](https://steamcommunity.com/sharedfiles/filedetails/?id=3802426237)에서 모드와 필수 모드 Harmony 2를 구독하고 활성화한 뒤, 도시에서 **Ctrl + /**를 눌러 행정 창을 여세요. 단축키는 옵션에서 변경할 수 있습니다.

## Source code notice

Copyright © Myungyom. All rights reserved.

The source code is publicly available for viewing. Modification, reuse, and redistribution of the project's code require prior written permission from the creator. GitHub's terms, including the ability to view and fork a public repository, still apply.

This notice applies to the project's own code. Third-party assets may have their own licenses; see the accompanying credits.

## 소스코드 이용 안내

저작권 © Myungyom. 모든 권리 보유.

소스코드는 열람할 수 있도록 공개되어 있습니다. 프로젝트 코드의 수정, 재사용 및 재배포는 사전에 제작자의 서면 허락이 필요합니다. 공개 저장소의 열람 및 포크를 포함한 GitHub 이용약관은 그대로 적용됩니다.

이 안내는 프로젝트 자체 코드에 적용됩니다. 제3자 에셋에는 별도의 라이선스가 적용될 수 있으므로 함께 제공된 출처 표기를 확인해 주세요.
