-- HeroDetailPanel routes button 7 to HeroEvaluateUIAdapter, independently
-- of its six ordinary tabs. Never call setHeroInfo here: it invokes the
-- baseline network proxy, and there is no local evaluation snapshot yet.
local data=require("scripts/client_data")
local vi=require("scripts/vi_VN")
local evaluate={}

function evaluate.open(layout,parent,heroInfo,modules,profile,active,message)
    local adapter=modules("HeroEvaluateUIAdapter")
    if not active() or not adapter.checkHeroAvailable(nil,heroInfo) then return end
    local page=layout("UI_heroDetail_evaluate")
    local list=page:getUIByName("ListView_evaluate")
    local button=page:getUIByName("Button_evaluate")
    local ok,config=pcall(data.row,"current_config","current_config",1)
    local limit=ok and config and tonumber(config.evaluate_lv_limit)
    local paused=profile.chat_barrage_close==true or profile.chat_barrage_close==1
    local reason=paused and vi.hero_evaluate_paused or vi.hero_evaluate_unavailable

    -- An unavailable service is not evidence of zero comments or unused
    -- votes. Keep the list empty and center the service notice over it.
    list:removeAllItems()
    list:setTouchEnabled(false)
    local notice=Label:create()
    notice:setFontSize(22)
    notice:setColor(ccc3(0xce,0xba,0xad))
    notice:setTextHorizontalAlignment(1)
    notice:setText(reason)
    local size=list:getSize()
    notice:setAnchorPoint(ccp(0.5,0.5))
    notice:setPosition(ccp(list:getPositionX()+size.width/2,list:getPositionY()+size.height/2))
    page:getUIByName("Image_bg1"):addChild(notice)
    button:setTitleText(vi.hero_evaluate_title)
    button:enableTitleStroke(ccc3(0x5c,0x33,0x20),1,true)
    local binding={}
    function binding:onButtonEvaluate()
        if not active() then return end
        -- The level limit guards writing, not viewing. The following
        -- daily-count check needs a real response from the local service.
        if not paused and limit and type(profile.level)=="number" and profile.level<limit then
            message(string.format(lang("heroFormation_11"),limit))
        else
            message(reason)
        end
    end
    page:addEvent(adapter.createEventTable(binding))
    page:addTouchBeginSoundMap(adapter.createTabSound())
    parent.root:addChild(page.root)
    return page
end

return evaluate
