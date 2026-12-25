#version 110

#ifdef VERTEX_SHADER
uniform mat4 ProjectionMatrix;

attribute vec2 InPosition;
attribute vec4 InColor;
attribute vec2 InTexCoord;

varying vec4 Color;
varying vec2 TexCoord;
varying vec2 ScreenSize;

void main( void )
{
    gl_Position = ProjectionMatrix * vec4( InPosition, 0.0, 1.0 );
    Color = InColor;
    TexCoord = InTexCoord;

    // Вычисляем реальное разрешение экрана из ортографической матрицы движка
    ScreenSize = vec2( 2.0 / ProjectionMatrix[0][0], abs( 2.0 / ProjectionMatrix[1][1] ) );
}
#endif

#ifdef FRAGMENT_SHADER
uniform sampler2D ColorMap;

varying vec4 Color;
varying vec2 TexCoord;
varying vec2 ScreenSize;

void main( void )
{
    // НАСТРОЙКИ 
    float enableGreenToWhite = 1.0;    // включить замену зеленого текста на белый
    float brightness = 0.85;   // яркость
    float contrast   = 1.35;   // контрастность
    float saturation = 1.25;   // насыщенность

    // ЗОНЫ В ПРОЦЕНТАХ ОТ РАЗМЕРА ЭКРАНА (0.0 = 0%, 1.0 = 100%)
    float topPercent   = 0.78; // Верхняя зона: всё что выше 78% высоты экрана (верхние 22%)
    float leftPercent  = 0.22; // Левая зона: первые 22% ширины экрана
    float rightPercent = 0.78; // Правая зона: последние 22% ширины экрана (от 78% до 100%)

    // Перевод координат пикселя в относительные проценты (от 0.0,0.0 до 1.0,1.0)
    vec2 normScreen = gl_FragCoord.xy / ScreenSize;

    vec4 texColor = texture2D( ColorMap, TexCoord );

    float maxC = max( Color.r, max( Color.g, Color.b ) );
    float minC = min( Color.r, min( Color.g, Color.b ) );

    bool isOriginalWhite = ( ( maxC - minC ) < 0.12 && maxC > 0.5 );

    vec3 col = texColor.rgb * 2.0;

    if ( !isOriginalWhite && enableGreenToWhite > 0.5 && Color.g > ( Color.r + 0.15 ) && Color.g > ( Color.b + 0.15 ) )
    {
        col *= maxC;
    }
    else
    {
        col *= Color.rgb;
    }

    // Проверка попадания в углы в процентных координатах
    bool isCornerZone = ( normScreen.y > topPercent && ( normScreen.x > rightPercent || normScreen.x < leftPercent ) );

    if ( isCornerZone && !isOriginalWhite )
    {
        // Подкраска в ярко-синий осветленный цвет (R, G, B)
        // B (2.5) дает мощный синий, G (1.3) и R (0.8) дают яркость и осветление без ухода в бирюзовый
        col *= vec3( 0.8, 1.3, 2.5 );
    }

    col *= brightness;

    if ( maxC > 0.2 )
    {
        col = ( col - 0.5 ) * contrast + 0.5;
    }

    float gray = dot( col, vec3( 0.299, 0.587, 0.114 ) );
    col = clamp( mix( vec3( gray ), col, saturation ), 0.0, 1.0 );

    if ( isOriginalWhite )
    {
        col *= vec3( 0.784, 0.47, 0.2 );
        col *= 1.5;
        col = clamp( col, 0.0, 1.0 );
    }

    gl_FragColor.rgb = col;
    gl_FragColor.a = texColor.a * Color.a;
}
#endif